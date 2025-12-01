using PdfSharp.Pdf;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;
using AutomatedHTSCheckerApp.Models;
using System.Text.RegularExpressions;

namespace AutomatedHTSCheckerApp.Services
{
    public class PdfParserService
    {
        public PdfForm7501 ParseForm7501(string filePath)
        {
            var form = new PdfForm7501
            {
                FileName = Path.GetFileName(filePath),
                FilePath = filePath
            };

            var text = ExtractTextFromPdf(filePath);

            // Extract container number
            var containerMatch = Regex.Match(text, @"Container\s+No[:\s]+([A-Z0-9]+)", RegexOptions.IgnoreCase);
            if (containerMatch.Success)
            {
                form.ContainerNumber = containerMatch.Groups[1].Value;
            }

            // Extract entry number
            var entryMatch = Regex.Match(text, @"Entry\s+No[:\s]+([0-9\-]+)", RegexOptions.IgnoreCase);
            if (entryMatch.Success)
            {
                form.EntryNumber = entryMatch.Groups[1].Value;
            }

            // Parse line items - looking for table structure
            form.LineItems = ParseLineItems(text);

            return form;
        }

        private string ExtractTextFromPdf(string filePath)
        {
            var text = new System.Text.StringBuilder();
            
            try
            {
                var document = PdfReader.Open(filePath, PdfDocumentOpenMode.Import);
                
                foreach (PdfPage page in document.Pages)
                {
                    var content = ContentReader.ReadContent(page);
                    ExtractText(content, text);
                    text.AppendLine();
                }
                
                document.Close();
            }
            catch (Exception ex)
            {
                throw new Exception($"Error extracting text from PDF: {ex.Message}", ex);
            }
            
            return text.ToString();
        }

        private void ExtractText(CObject? cObject, System.Text.StringBuilder text)
        {
            if (cObject == null) return;

            if (cObject is COperator op)
            {
                if (op.OpCode.Name == OpCodeName.Tj.ToString() || 
                    op.OpCode.Name == OpCodeName.TJ.ToString())
                {
                    foreach (var element in op.Operands)
                    {
                        ExtractText(element, text);
                    }
                }
            }
            else if (cObject is CSequence sequence)
            {
                foreach (var element in sequence)
                {
                    ExtractText(element, text);
                }
            }
            else if (cObject is CString str)
            {
                text.Append(str.Value);
            }
            else if (cObject is CArray array)
            {
                foreach (var element in array)
                {
                    ExtractText(element, text);
                }
            }
        }

        private List<Form7501LineItem> ParseLineItems(string text)
        {
            var lineItems = new List<Form7501LineItem>();
            
            // Pattern to match line items in the table
            // Looking for: Line number, SKU, Description, HTS Code, Duty %
            // This regex pattern looks for rows that have a line number followed by SKU, description, HTS code
            var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            int lineNumber = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                
                // Look for lines that start with a number (line number) followed by what looks like a SKU
                // Pattern: number, SKU (alphanumeric), description, HTS code (8-10 digits), duty rate
                var lineItemMatch = Regex.Match(line, @"^(\d+)\s+([A-Z0-9]+)\s+(.+?)\s+(\d{8,10})\s+([\d.]+)", RegexOptions.IgnoreCase);
                
                if (lineItemMatch.Success)
                {
                    lineNumber = int.Parse(lineItemMatch.Groups[1].Value);
                    var sku = lineItemMatch.Groups[2].Value;
                    var description = lineItemMatch.Groups[3].Value.Trim();
                    var htsCode = lineItemMatch.Groups[4].Value;
                    var dutyRate = decimal.Parse(lineItemMatch.Groups[5].Value);

                    lineItems.Add(new Form7501LineItem
                    {
                        LineNumber = lineNumber,
                        Sku = sku,
                        HtsCode = htsCode,
                        Description = description,
                        DutyRate = dutyRate
                    });
                }
                else
                {
                    // Try alternative pattern - sometimes data is in columns
                    // Look for patterns like: "1 ABC123 Instant Coffee 21069099 5.0"
                    var altMatch = Regex.Match(line, @"^(\d+)\s+([A-Z]{2,}[0-9]{2,})\s+(.+?)\s+(\d{8,10})", RegexOptions.IgnoreCase);
                    if (altMatch.Success)
                    {
                        lineNumber = int.Parse(altMatch.Groups[1].Value);
                        var sku = altMatch.Groups[2].Value;
                        var restOfLine = altMatch.Groups[3].Value;
                        var htsCode = altMatch.Groups[4].Value;
                        
                        // Try to extract description and duty rate separately
                        var descAndDuty = restOfLine.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        var description = string.Join(" ", descAndDuty.Take(descAndDuty.Length - 1));
                        var dutyRateStr = descAndDuty.LastOrDefault();
                        decimal? dutyRate = null;
                        if (decimal.TryParse(dutyRateStr, out var dr))
                        {
                            dutyRate = dr;
                        }

                        lineItems.Add(new Form7501LineItem
                        {
                            LineNumber = lineNumber,
                            Sku = sku,
                            HtsCode = htsCode,
                            Description = description,
                            DutyRate = dutyRate
                        });
                    }
                }
            }

            // If no items found with regex, try a simpler approach
            // Look for HTS codes (8-10 digits) and try to find associated SKUs nearby
            if (lineItems.Count == 0)
            {
                lineItems = ParseLineItemsFallback(text);
            }

            return lineItems;
        }

        private List<Form7501LineItem> ParseLineItemsFallback(string text)
        {
            var lineItems = new List<Form7501LineItem>();
            var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            
            int lineNum = 1;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                
                // Look for HTS codes (8-10 digits)
                var htsMatches = Regex.Matches(line, @"\b(\d{8,10})\b");
                
                foreach (Match htsMatch in htsMatches)
                {
                    var htsCode = htsMatch.Value;
                    var context = line;
                    
                    // Try to find SKU nearby (alphanumeric code, typically 3-10 chars)
                    var skuMatch = Regex.Match(context, @"\b([A-Z]{2,}[0-9]{2,}|[A-Z0-9]{3,10})\b", RegexOptions.IgnoreCase);
                    var sku = skuMatch.Success ? skuMatch.Value : $"UNKNOWN_{lineNum}";
                    
                    // Extract description (text before HTS code)
                    var descMatch = Regex.Match(context, @"(.+?)\s+" + Regex.Escape(htsCode));
                    var description = descMatch.Success ? descMatch.Groups[1].Value.Trim() : null;
                    
                    lineItems.Add(new Form7501LineItem
                    {
                        LineNumber = lineNum++,
                        Sku = sku,
                        HtsCode = htsCode,
                        Description = description
                    });
                }
            }

            return lineItems;
        }
    }
}
