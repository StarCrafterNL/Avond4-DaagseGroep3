using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Avond4DaagseEfCore.Data;

namespace Avond4Daagse.Services
{
    public static class EvenementSessieHelper
    {
        public static async Task<int?> GetActiefEvenementIdAsync(AppDbContext context, ClaimsPrincipal user)
        {
            string? userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int gebruikerId))
            {
                return null;
            }

            string? claimEvId = user.FindFirstValue("ActiefEvenementId");
            if (int.TryParse(claimEvId, out int gekozenId))
            {
                bool heeftToegang = await context.EvenementGebruikers
                    .AnyAsync(eg => eg.GebruikerId == gebruikerId && eg.EvenementId == gekozenId);
                if (heeftToegang) return gekozenId;
            }

            return await context.EvenementGebruikers
                .Where(eg => eg.GebruikerId == gebruikerId)
                .OrderByDescending(eg => eg.GekoppeldOp)
                .Select(eg => (int?)eg.EvenementId)
                .FirstOrDefaultAsync();
        }
    }
}