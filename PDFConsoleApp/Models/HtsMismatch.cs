namespace AutomatedHTSCheckerApp.Models
{
    public class HtsMismatch
    {
        public string Sku { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string HtsCodeFromPdf { get; set; } = string.Empty;
        public string CorrectHtsCode { get; set; } = string.Empty;
        public string? ContainerNumber { get; set; }
        public string? EntryNumber { get; set; }
        public string FileName { get; set; } = string.Empty;
    }
}

