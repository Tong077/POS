namespace POS_System.Service
{
    // Makes an Excel file of a whole list
    public interface IExportRepository
    {
        Task<byte[]?> CreateAsync(string list);   // products, customers, suppliers, inventory, sales. null = unknown list
    }
}
