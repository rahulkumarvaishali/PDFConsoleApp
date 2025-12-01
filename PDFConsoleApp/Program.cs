using AutomatedHTSCheckerApp.Services;
using AutomatedHTSCheckerApp.Models;
using PdfSharp.Drawing;

namespace AutomatedHTSCheckerApp
{
    class Program
    {
        private static DatabaseService? _dbService;
        private static PdfParserService? _pdfParser;
        private static ExcelService? _excelService;
        private static EmailService? _emailService;

        static void Main(string[] args)
        {
            Console.WriteLine("================================================");
            Console.WriteLine("  AUTOMATED HTS CODE CHECKING AND REPORTING");
            Console.WriteLine("================================================");
            Console.WriteLine();

            // Initialize services
            _dbService = new DatabaseService();
            _pdfParser = new PdfParserService();
            _excelService = new ExcelService();
            _emailService = new EmailService();

            // Main menu
            while (true)
            {
                Console.WriteLine("\nMain Menu:");
                Console.WriteLine("1. Import HTS codes from Excel (Olivia's list)");
                Console.WriteLine("2. Upload and process CBP Form 7501 PDF");
                Console.WriteLine("3. Process all PDFs in a folder");
                Console.WriteLine("4. Generate sample test PDF");
                Console.WriteLine("5. Exit");
                Console.Write("\nSelect an option (1-5): ");

                var choice = Console.ReadLine();

                try
                {
                    switch (choice)
                    {
                        case "1":
                            ImportHtsCodesFromExcel();
                            break;
                        case "2":
                            ProcessSinglePdf();
                            break;
                        case "3":
                            ProcessPdfFolder();
                            break;
                        case "4":
                            GenerateSamplePdf();
                            break;
                        case "5":
                            Console.WriteLine("Exiting...");
                            return;
                        default:
                            Console.WriteLine("Invalid option. Please try again.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                    Console.WriteLine($"Stack trace: {ex.StackTrace}");
                }
            }
        }

        static void ImportHtsCodesFromExcel()
        {
            Console.Write("\nEnter path to Excel file with HTS codes: ");
            var excelPath = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(excelPath) || !File.Exists(excelPath))
            {
                Console.WriteLine("File not found. Please check the path.");
                return;
            }

            Console.WriteLine("Importing HTS codes from Excel...");
            _excelService!.ImportHtsCodesFromExcel(excelPath, _dbService!);
            Console.WriteLine("Import completed successfully!");
        }

        static void ProcessSinglePdf()
        {
            Console.Write("\nEnter path to CBP Form 7501 PDF file: ");
            var pdfPath = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath))
            {
                Console.WriteLine("File not found. Please check the path.");
                return;
            }

            ProcessPdfFile(pdfPath);
        }

        static void ProcessPdfFolder()
        {
            Console.Write("\nEnter path to folder containing PDF files: ");
            var folderPath = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                Console.WriteLine("Folder not found. Please check the path.");
                return;
            }

            var pdfFiles = Directory.GetFiles(folderPath, "*.pdf", SearchOption.AllDirectories);
            Console.WriteLine($"Found {pdfFiles.Length} PDF file(s).");

            if (pdfFiles.Length == 0)
            {
                Console.WriteLine("No PDF files found in the specified folder.");
                return;
            }

            Console.Write("Process all files? (y/n): ");
            var confirm = Console.ReadLine()?.ToLower();

            if (confirm != "y")
            {
                Console.WriteLine("Operation cancelled.");
                return;
            }

            int processed = 0;
            int errors = 0;

            foreach (var pdfFile in pdfFiles)
            {
                try
                {
                    Console.WriteLine($"\nProcessing: {Path.GetFileName(pdfFile)}");
                    ProcessPdfFile(pdfFile);
                    processed++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error processing {Path.GetFileName(pdfFile)}: {ex.Message}");
                    errors++;
                }
            }

            Console.WriteLine($"\nProcessing complete. Successfully processed: {processed}, Errors: {errors}");
        }

        static void ProcessPdfFile(string pdfPath)
        {
            Console.WriteLine($"\nStep 1: Parsing PDF file...");
            var form = _pdfParser!.ParseForm7501(pdfPath);

            Console.WriteLine($"  - Container Number: {form.ContainerNumber ?? "Not found"}");
            Console.WriteLine($"  - Entry Number: {form.EntryNumber ?? "Not found"}");
            Console.WriteLine($"  - Line Items Found: {form.LineItems.Count}");

            if (form.LineItems.Count == 0)
            {
                Console.WriteLine("WARNING: No line items found in PDF. The PDF may not be in the expected format.");
                return;
            }

            Console.WriteLine("\nStep 2: Saving PDF data to database...");
            var formId = _dbService!.SavePdfForm(form);
            Console.WriteLine($"  - Saved with ID: {formId}");

            Console.WriteLine("\nStep 3: Comparing HTS codes...");
            var mismatches = _dbService.GetHtsMismatches(formId);

            if (mismatches.Count > 0)
            {
                Console.WriteLine($"  - Found {mismatches.Count} HTS code mismatch(es):");
                foreach (var mismatch in mismatches)
                {
                    Console.WriteLine($"    * SKU: {mismatch.Sku}");
                    Console.WriteLine($"      PDF HTS: {mismatch.HtsCodeFromPdf} | Correct HTS: {mismatch.CorrectHtsCode}");
                }

                Console.WriteLine("\nStep 4: Sending email report...");
                _emailService!.SendHtsMismatchReport(mismatches, form.FileName);
            }
            else
            {
                Console.WriteLine("  - All HTS codes match! No mismatches found.");
            }

            Console.WriteLine("\nProcessing completed successfully!");
        }

        static void GenerateSamplePdf()
        {
            Console.WriteLine("\nGenerating sample 7501-style PDF...");

            string outputFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestPdfs");
            Directory.CreateDirectory(outputFolder);

            string pdfPath = Path.Combine(outputFolder, "Sample_7501_Test.pdf");

            CreateSample7501Pdf(pdfPath);

            Console.WriteLine("PDF generated at:");
            Console.WriteLine(pdfPath);
        }

        private static void CreateSample7501Pdf(string filePath)
        {
            // Create a new PDF document
            PdfSharp.Pdf.PdfDocument document = new PdfSharp.Pdf.PdfDocument();
            document.Info.Title = "Sample CBP Form 7501 (Test)";

            // Create an empty page
            PdfSharp.Pdf.PdfPage page = document.AddPage();

            // Get an XGraphics object for drawing
            XGraphics gfx = XGraphics.FromPdfPage(page);

            // Fonts
            XFont titleFont = new XFont("Arial", 16, XFontStyleEx.Bold);
            XFont headerFont = new XFont("Arial", 12, XFontStyleEx.Bold);
            XFont textFont = new XFont("Arial", 10, XFontStyleEx.Regular);
            XUnitPt y = XUnitPt.FromPoint(40);

            // Title
            gfx.DrawString("CBP Form 7501 - Entry Summary (TEST)", titleFont, XBrushes.Black, 
                new XRect(XUnitPt.FromPoint(40), y, XUnitPt.FromPoint(page.Width.Point - 80), XUnitPt.FromPoint(30)), XStringFormats.TopLeft);
            y = XUnitPt.FromPoint(y.Point + 40);

            // Basic container / summary info
            gfx.DrawString("Importer: Babco Imports LLC", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            y = XUnitPt.FromPoint(y.Point + 18);
            gfx.DrawString("Container No: CONT123456", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            y = XUnitPt.FromPoint(y.Point + 18);
            gfx.DrawString("Entry No: 2025-000123", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            y = XUnitPt.FromPoint(y.Point + 30);

            // Table header
            gfx.DrawString("Line", headerFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            gfx.DrawString("SKU", headerFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(90), y));
            gfx.DrawString("Description", headerFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(190), y));
            gfx.DrawString("HTS Code", headerFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(360), y));
            gfx.DrawString("Duty %", headerFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(460), y));
            y = XUnitPt.FromPoint(y.Point + 18);

            // Horizontal line under header
            gfx.DrawLine(XPens.Black, XUnitPt.FromPoint(40), y, XUnitPt.FromPoint(page.Width.Point - 40), y);
            y = XUnitPt.FromPoint(y.Point + 10);

            // Line 1 – good HTS
            gfx.DrawString("1", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            gfx.DrawString("ABC123", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(90), y));
            gfx.DrawString("Instant Coffee 250g", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(190), y));
            gfx.DrawString("21069099", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(360), y));
            gfx.DrawString("5.0", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(460), y));
            y = XUnitPt.FromPoint(y.Point + 16);

            // Line 2 – wrong HTS (for testing mismatch)
            gfx.DrawString("2", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            gfx.DrawString("XYZ555", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(90), y));
            gfx.DrawString("Roasted Coffee Beans 1kg", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(190), y));
            gfx.DrawString("09012110", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(360), y)); // intentionally "wrong"
            gfx.DrawString("3.0", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(460), y));
            y = XUnitPt.FromPoint(y.Point + 16);

            // Line 3 – another SKU
            gfx.DrawString("3", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(40), y));
            gfx.DrawString("DEF789", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(90), y));
            gfx.DrawString("Milk Powder 500g", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(190), y));
            gfx.DrawString("04022190", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(360), y));
            gfx.DrawString("7.5", textFont, XBrushes.Black, new XPoint(XUnitPt.FromPoint(460), y));
            y = XUnitPt.FromPoint(y.Point + 30);

            // Footer note
            gfx.DrawString("NOTE: This is a TEST document generated for HTS audit parsing.", textFont, 
                XBrushes.Gray, new XPoint(XUnitPt.FromPoint(40), y));

            // Save the document
            document.Save(filePath);
            document.Close();
        }
    }
}
