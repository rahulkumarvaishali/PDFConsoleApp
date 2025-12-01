using OfficeOpenXml;
using AutomatedHTSCheckerApp.Services;

namespace AutomatedHTSCheckerApp.Services
{
    public class ExcelService
    {
        public void ImportHtsCodesFromExcel(string excelPath, DatabaseService dbService)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            
            using var package = new ExcelPackage(new FileInfo(excelPath));
            var worksheet = package.Workbook.Worksheets[0]; // First sheet

            if (worksheet == null)
            {
                throw new Exception("Excel file does not contain any worksheets.");
            }

            int rowCount = worksheet.Dimension?.Rows ?? 0;
            int colCount = worksheet.Dimension?.Columns ?? 0;

            if (rowCount == 0)
            {
                throw new Exception("Excel file is empty.");
            }

            // Try to find header row (look for "SKU" or "HTS" columns)
            int headerRow = 1;
            int skuCol = -1;
            int htsCol = -1;
            int descCol = -1;

            for (int col = 1; col <= colCount; col++)
            {
                var headerValue = worksheet.Cells[headerRow, col].Text?.ToUpper() ?? "";
                if (headerValue.Contains("SKU"))
                {
                    skuCol = col;
                }
                else if (headerValue.Contains("HTS") || headerValue.Contains("CODE"))
                {
                    htsCol = col;
                }
                else if (headerValue.Contains("DESC") || headerValue.Contains("DESCRIPTION"))
                {
                    descCol = col;
                }
            }

            // If not found in first row, try second row
            if (skuCol == -1 || htsCol == -1)
            {
                headerRow = 2;
                for (int col = 1; col <= colCount; col++)
                {
                    var headerValue = worksheet.Cells[headerRow, col].Text?.ToUpper() ?? "";
                    if (headerValue.Contains("SKU") && skuCol == -1)
                    {
                        skuCol = col;
                    }
                    else if ((headerValue.Contains("HTS") || headerValue.Contains("CODE")) && htsCol == -1)
                    {
                        htsCol = col;
                    }
                    else if ((headerValue.Contains("DESC") || headerValue.Contains("DESCRIPTION")) && descCol == -1)
                    {
                        descCol = col;
                    }
                }
            }

            if (skuCol == -1 || htsCol == -1)
            {
                throw new Exception("Could not find SKU and HTS Code columns in Excel file. Please ensure columns are labeled 'SKU' and 'HTS' or 'HTS Code'.");
            }

            // Import data starting from row after header
            int startRow = headerRow + 1;
            int importedCount = 0;

            for (int row = startRow; row <= rowCount; row++)
            {
                var sku = worksheet.Cells[row, skuCol].Text?.Trim();
                var htsCode = worksheet.Cells[row, htsCol].Text?.Trim();
                var description = descCol > 0 ? worksheet.Cells[row, descCol].Text?.Trim() : null;

                if (!string.IsNullOrWhiteSpace(sku) && !string.IsNullOrWhiteSpace(htsCode))
                {
                    dbService.UpsertHtsCode(sku, htsCode, description);
                    importedCount++;
                }
            }

            Console.WriteLine($"Imported {importedCount} HTS codes from Excel file.");
        }
    }
}

