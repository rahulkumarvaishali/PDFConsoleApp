namespace AutomatedHTSCheckerApp.Models
{
    public class PdfForm7501
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string? ContainerNumber { get; set; }
        public string? EntryNumber { get; set; }
        public DateTime UploadDate { get; set; } = DateTime.Now;
        public DateTime? ProcessedDate { get; set; }
        public List<Form7501LineItem> LineItems { get; set; } = new();
    }

    public class Form7501LineItem
    {
        public int Id { get; set; }
        public int PdfForm7501Id { get; set; }
        public int LineNumber { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string HtsCode { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal? DutyRate { get; set; }
    }
}

