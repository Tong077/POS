using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using X.PagedList;

namespace POS_System.Helpers
{
    // Search and pages for every table. The address has ?q=text&page=2&size=25
    public static class PagingHelper
    {
        public static readonly int[] Sizes = { 10, 25, 50 };

        public static string GetSearch(this HttpRequest request) => request.Query["q"].ToString().Trim();

        public static int GetPage(this HttpRequest request) =>
            int.TryParse(request.Query["page"], out var page) && page > 0 ? page : 1;

        public static int GetPageSize(this HttpRequest request) =>
            int.TryParse(request.Query["size"], out var size) && Sizes.Contains(size) ? size : Sizes[0];

        // For lists that are already read. text = the words of one row that can be searched
        public static IPagedList<T> ToPage<T>(this Controller controller, IEnumerable<T> items, Func<T, string?> text)
        {
            var words = controller.Request.GetSearch().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var found = items.Where(item => words.Length == 0 || HasWords(text(item) ?? "", words)).ToList();
            var size = controller.Request.GetPageSize();
            var page = LastPage(controller.Request.GetPage(), size, found.Count);
            return new StaticPagedList<T>(found.Skip((page - 1) * size).Take(size), page, size, found.Count);
        }

        // For big tables: the database reads only one page
        public static async Task<IPagedList<T>> ToPageAsync<T>(this IQueryable<T> query, int page, int size)
        {
            var total = await query.CountAsync();
            page = LastPage(page, size, total);
            return new StaticPagedList<T>(await query.Skip((page - 1) * size).Take(size).ToListAsync(), page, size, total);
        }

        // The same address with another page
        public static string PageUrl(this HttpRequest request, int page)
        {
            var query = request.Query.Where(q => q.Key != "page").ToDictionary(q => q.Key, q => (string?)q.Value.ToString());
            if (page > 1) query["page"] = page.ToString();
            return QueryHelpers.AddQueryString(request.PathBase + request.Path, query);
        }

        private static bool HasWords(string text, string[] words) =>
            words.All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

        // Page 9 of 3 (for example after a delete) shows page 3
        private static int LastPage(int page, int size, int total) =>
            Math.Min(page, Math.Max(1, (int)Math.Ceiling(total / (double)size)));
    }
}
