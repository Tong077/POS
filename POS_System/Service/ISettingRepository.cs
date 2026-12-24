using POS_System.Models;

namespace POS_System.Service
{
    public interface ISettingRepository
    {
        PosSettings Get();
        Task SaveAsync(PosSettings settings);
    }
}
