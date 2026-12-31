using System.ComponentModel.DataAnnotations;

namespace POS_System.Models
{
    // One line on the Activity log page: who did what, and when. Nobody can change or delete a line in the system
    public class ActivityLog
    {
        public int ActivityLogId { get; set; }
        public DateTime CreatedAt { get; set; }
        [MaxLength(450)]
        public string? UserId { get; set; }
        [MaxLength(256)]
        public string? UserName { get; set; } // kept here, so the name is still there when the user is deleted
        [MaxLength(30)]
        public string Area { get; set; } = "";
        [MaxLength(600)]
        public string Text { get; set; } = "";
        public bool Important { get; set; }   // deleted, refunded, wrong password, cash that does not match
        [MaxLength(45)]
        public string? IpAddress { get; set; }
    }
}
