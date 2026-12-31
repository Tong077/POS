using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace POS_System.Models
{
    // Money the shop pays: rent, electricity, ice... (new stock is not an expense, it is already in the product cost)
    public class Expense
    {
        public static readonly string[] Types = { "Rent", "Electricity", "Water", "Staff pay", "Transport", "Internet", "Ice", "Repair" };

        [Key]
        public int ExpenseId { get; set; }
        [Required(ErrorMessage = "Please choose the date.")]
        public DateTime Date { get; set; } = DateTime.Now;
        [Required(ErrorMessage = "Please write what you paid for."), StringLength(60)]
        public string Type { get; set; } = "";
        [Range(0.01, 10_000_000_000, ErrorMessage = "Please enter the amount.")]
        public decimal Amount { get; set; }
        [MaxLength(3)]
        public string Currency { get; set; } = "USD";
        [StringLength(200)]
        public string? Note { get; set; }

        [BindNever]
        public decimal ExchangeRate { get; set; } // riel for 1 USD on that day
        [BindNever, MaxLength(450)]
        public string? UserId { get; set; }
        [BindNever, MaxLength(256)]
        public string? CashierName { get; set; }
        [BindNever]
        public int? CashShiftId { get; set; }     // not empty = the cash came from the drawer
    }
}
