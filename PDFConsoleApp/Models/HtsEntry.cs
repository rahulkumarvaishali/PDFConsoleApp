namespace AutomatedHTSCheckerApp.Models
{
    public class HtsEntry
    {
        public int Id { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string HtsCode { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime CreatedDate { get; set; } = DateTime.Now;
    }
}

