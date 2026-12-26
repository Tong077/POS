namespace POS_System.Models.DTO
{
    // One line in the search window (Ctrl + K)
    public class SearchResult
    {
        public string Group { get; set; } = "";
        public string Text { get; set; } = "";
        public string? Note { get; set; }
        public string Icon { get; set; } = "icon-arrow-right-circle";
        public string Url { get; set; } = "";
    }
}
