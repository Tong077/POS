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
                .Take(100)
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

        // Opening cash + cash received - change given - cash refunds
        private async Task FillExpectedAsync(CashShift shift)
        {
            var cash = _context.sales.Where(s => s.PaymentMethod == "Cash");
            var sold = cash.Where(s => s.CashShiftId == shift.CashShiftId);
            var refunded = cash.Where(s => s.RefundShiftId == shift.CashShiftId);

            shift.ExpectedUSD = shift.OpeningUSD
                + await sold.SumAsync(s => s.PaidUSD)
                - await sold.Where(s => s.Currency == "USD").SumAsync(s => s.ChangeAmount)
                - await refunded.Where(s => s.Currency == "USD").SumAsync(s => s.TotalAmount ?? 0);
            shift.ExpectedKHR = shift.OpeningKHR
                + await sold.SumAsync(s => s.PaidKHR)
                - await sold.Where(s => s.Currency == "KHR").SumAsync(s => s.ChangeAmount)
                - await refunded.Where(s => s.Currency == "KHR").SumAsync(s => s.TotalAmount ?? 0);
        }
    }
}
