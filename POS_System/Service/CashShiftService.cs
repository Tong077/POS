using Microsoft.EntityFrameworkCore;
using POS_System.Data;
using POS_System.Models;

namespace POS_System.Service
{
    public class CashShiftService : ICashShiftRepository
    {
        private readonly EntityConntext _context;
        public CashShiftService(EntityConntext context)
        {
            _context = context;
        }

        // For an open shift, ExpectedUSD / ExpectedKHR are calculated live
        public async Task<CashShift?> GetOpenShiftAsync(string userId)
        {
            var shift = await _context.CashShifts.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId && s.ClosedAt == null);
            if (shift != null) await FillExpectedAsync(shift);
            return shift;
        }

        public async Task<List<CashShift>> GetAllAsync(string? userId)
        {
            return await _context.CashShifts.AsNoTracking()
                .Where(s => s.ClosedAt != null && (userId == null || s.UserId == userId))
                .OrderByDescending(s => s.CashShiftId)
                .ToListAsync();
        }

        public async Task<(bool Success, string? Error)> OpenAsync(string userId, string? cashierName, decimal openingUsd, decimal openingKhr)
        {
            if (openingUsd < 0 || openingKhr < 0) return (false, "Cash cannot be negative.");
            if (await _context.CashShifts.AnyAsync(s => s.UserId == userId && s.ClosedAt == null))
                return (false, "You already have an open shift.");

            _context.CashShifts.Add(new CashShift { UserId = userId, CashierName = cashierName, OpeningUSD = openingUsd, OpeningKHR = openingKhr });
            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<(bool Success, string? Error, CashShift? Shift)> CloseAsync(string userId, decimal countedUsd, decimal countedKhr, string? note)
        {
            if (countedUsd < 0 || countedKhr < 0) return (false, "Cash cannot be negative.", null);
            if (note?.Length > 300) return (false, "The note is too long.", null);

            var shift = await _context.CashShifts.FirstOrDefaultAsync(s => s.UserId == userId && s.ClosedAt == null);
            if (shift == null) return (false, "You do not have an open shift.", null);

            await FillExpectedAsync(shift);
            shift.CountedUSD = countedUsd;
            shift.CountedKHR = countedKhr;
            shift.Note = note;
            shift.ClosedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            return (true, null, shift);
        }

        // Opening cash + cash received + old debts paid in cash - change given - cash refunds - expenses
        private async Task FillExpectedAsync(CashShift shift)
        {
            var id = shift.CashShiftId;
            // Pay later: the customer can already pay a part in cash
            var sold = _context.sales.Where(s => s.CashShiftId == id && (s.PaymentMethod == "Cash" || s.PaymentMethod == PaymentMethod.Debt));
            async Task<decimal> Other(string currency) =>
                await _context.CustomerPayments.Where(p => p.CashShiftId == id && p.PaymentMethod == "Cash" && p.Currency == currency).SumAsync(p => p.Amount)
                - await _context.SaleRefunds.Where(r => r.CashShiftId == id && r.Currency == currency).SumAsync(r => r.CashAmount)
                - await _context.Expenses.Where(e => e.CashShiftId == id && e.Currency == currency).SumAsync(e => e.Amount);

            shift.ExpectedUSD = shift.OpeningUSD
                + await sold.SumAsync(s => s.PaidUSD)
                - await sold.Where(s => s.Currency == "USD").SumAsync(s => s.ChangeAmount)
                + await Other("USD");
            shift.ExpectedKHR = shift.OpeningKHR
                + await sold.SumAsync(s => s.PaidKHR)
                - await sold.Where(s => s.Currency == "KHR").SumAsync(s => s.ChangeAmount)
                + await Other("KHR");
        }
    }
}
