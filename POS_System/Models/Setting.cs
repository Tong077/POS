using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // One row for each value of the Shop Settings page
    public class Setting
    {
        [Key, MaxLength(60)]
        public string Name { get; set; } = "";
        [MaxLength(400)]
        public string? Value { get; set; }
    }
}
