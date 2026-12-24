using POS_System.Models;

namespace POS_System.Service
{
    public interface IKhqrRepository
    {
        // Svg = the picture to scan, Code = the text inside it
        (string? Svg, string? Code, string? Error) Create(decimal amount, string currency, PosSettings settings);
    }
}
