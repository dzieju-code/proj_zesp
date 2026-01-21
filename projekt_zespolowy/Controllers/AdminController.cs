using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using projekt_zespolowy.Data;
using projekt_zespolowy.Models;
using projekt_zespolowy.ViewModels;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace projekt_zespolowy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users.ToListAsync();
            var model = new List<UserBalanceViewModel>();

            foreach (var user in users)
            {
                // Obliczamy saldo dla każdego użytkownika
                var transactions = await _context.Transactions
                    .Where(t => t.ApplicationUserId == user.Id)
                    .ToListAsync();

                var income = transactions.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
                var expense = transactions.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);

                model.Add(new UserBalanceViewModel
                {
                    UserId = user.Id,
                    Email = user.Email,
                    TotalIncome = income,
                    TotalExpense = expense
                });
            }

            return View(model);
        }
    }
}