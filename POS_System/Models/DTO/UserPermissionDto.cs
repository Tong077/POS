namespace POS_System.Models.DTO
{
    // One user with all of their permissions
    public class UserPermissionDto
    {
        public string UserID { get; set; } = "";
        public string Name { get; set; } = "";
        public string? ImagePath { get; set; }
        public bool IsAdmin { get; set; }   // Admin can do everything
        public List<int> PermissionIds { get; set; } = new();
        public List<string> PermissionNames { get; set; } = new();
    }
}
