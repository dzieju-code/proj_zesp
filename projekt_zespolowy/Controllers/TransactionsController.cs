using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using projekt_zespolowy.Data;
using projekt_zespolowy.Models;

namespace projekt_zespolowy.Controllers
{
    [Authorize]
    public class TransactionsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TransactionsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private string GetCurrentUserId() => _userManager.GetUserId(User);

        // GET: Transactions
        public async Task<IActionResult> Index(string searchString, int? categoryId, DateTime? dateFrom, DateTime? dateTo, int? tagId)
        {
            var userId = GetCurrentUserId();

            var transactions = _context.Transactions
                .Include(t => t.Category)
                .Include(t => t.Tags) // Załaduj tagi, aby móc po nich filtrować i je wyświetlać
                .Where(t => t.ApplicationUserId == userId)
                .AsQueryable();

            // Filtrowanie po tekście
            if (!string.IsNullOrEmpty(searchString))
            {
                if (decimal.TryParse(searchString, out decimal amount))
                {
                    transactions = transactions.Where(t => t.Amount == amount || t.Description.Contains(searchString));
                }
                else
                {
                    transactions = transactions.Where(t => t.Description.Contains(searchString));
                }
            }

            // Filtrowanie po kategorii
            if (categoryId.HasValue)
            {
                transactions = transactions.Where(t => t.CategoryId == categoryId);
            }

            // Filtrowanie po dacie (od)
            if (dateFrom.HasValue)
            {
                transactions = transactions.Where(t => t.Date >= dateFrom.Value);
            }

            // Filtrowanie po dacie (do)
            if (dateTo.HasValue)
            {
                transactions = transactions.Where(t => t.Date <= dateTo.Value);
            }

            // NOWE: Filtrowanie po Tagu
            if (tagId.HasValue)
            {
                transactions = transactions.Where(t => t.Tags.Any(tag => tag.Id == tagId));
            }

            transactions = transactions.OrderByDescending(t => t.Date);

            // Przekazanie danych do widoku (zachowanie filtrów)
            ViewData["CurrentFilter"] = searchString;
            ViewData["DateFrom"] = dateFrom?.ToString("yyyy-MM-dd");
            ViewData["DateTo"] = dateTo?.ToString("yyyy-MM-dd");
            ViewData["SelectedCategoryId"] = categoryId;
            ViewData["SelectedTagId"] = tagId;

            ViewData["Categories"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == userId), "Id", "Name", categoryId);
            ViewBag.AllTags = new SelectList(_context.Tags, "Id", "Name", tagId);

            return View(await transactions.ToListAsync());
        }

        // GET: Transactions/Create
        public IActionResult Create()
        {
            var userId = GetCurrentUserId();

            ViewData["CategoryId"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == userId), "Id", "Name");

            // Pobieramy wszystkie dostępne tagi do checkboxów
            ViewBag.AvailableTags = _context.Tags.ToList();

            return View();
        }

        // POST: Transactions/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Description,Amount,Date,Type,CategoryId")] Transaction transaction, bool confirmExceeded = false, int[] selectedTags = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            transaction.ApplicationUserId = user.Id;

            // Usuwamy walidację dla powiązanych obiektów, które ustawiamy ręcznie
            ModelState.Remove("ApplicationUser");
            ModelState.Remove("ApplicationUserId");
            ModelState.Remove("Category");
            ModelState.Remove("Tags");

            if (ModelState.IsValid)
            {
                // 1. SPRAWDZANIE BUDŻETU (musi być PRZED zapisem)
                if (transaction.Type == TransactionType.Expense && transaction.CategoryId != null && !confirmExceeded)
                {
                    var budget = await _context.Budgets
                        .Include(b => b.Category)
                        .FirstOrDefaultAsync(b => b.CategoryId == transaction.CategoryId
                                               && b.Month.Month == transaction.Date.Month
                                               && b.Month.Year == transaction.Date.Year
                                               && b.ApplicationUserId == user.Id);

                    if (budget != null)
                    {
                        var currentSpent = await _context.Transactions
                            .Where(t => t.CategoryId == transaction.CategoryId
                                     && t.Date.Month == transaction.Date.Month
                                     && t.Date.Year == transaction.Date.Year
                                     && t.Type == TransactionType.Expense
                                     && t.ApplicationUserId == user.Id)
                            .SumAsync(t => t.Amount);

                        if (currentSpent + transaction.Amount > budget.Amount)
                        {
                            decimal overAmount = (currentSpent + transaction.Amount) - budget.Amount;

                            ViewBag.BudgetExceeded = true;
                            ViewBag.ExceededMessage = $"Uwaga! Ta transakcja przekroczy budżet w kategorii '{budget.Category?.Name}' o {overAmount:C}. Limit wynosi {budget.Amount:C}, a wydano już {currentSpent:C}. Czy na pewno chcesz kontynuować?";

                            // Przeładowanie list (Kategorii i Tagów) przed powrotem do widoku
                            ViewData["CategoryId"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == user.Id), "Id", "Name", transaction.CategoryId);
                            ViewBag.AvailableTags = _context.Tags.ToList();

                            return View(transaction);
                        }
                    }
                }

                // 2. PRZYPISANIE TAGÓW
                if (selectedTags != null)
                {
                    transaction.Tags = new List<Tag>();
                    foreach (var tagId in selectedTags)
                    {
                        var tag = await _context.Tags.FindAsync(tagId);
                        if (tag != null) transaction.Tags.Add(tag);
                    }
                }

                // 3. ZAPIS DO BAZY
                _context.Add(transaction);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // Jeśli ModelState jest nieprawidłowy, przeładuj dane do formularza
            ViewData["CategoryId"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == user.Id), "Id", "Name", transaction.CategoryId);
            ViewBag.AvailableTags = _context.Tags.ToList();

            return View(transaction);
        }

        // GET: Transactions/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var userId = GetCurrentUserId();
            var transaction = await _context.Transactions.FindAsync(id);

            if (transaction == null || transaction.ApplicationUserId != userId)
            {
                return NotFound();
            }

            ViewData["CategoryId"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == userId), "Id", "Name", transaction.CategoryId);
            return View(transaction);
        }

        // POST: Transactions/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Description,Amount,Date,Type,CategoryId")] Transaction transaction)
        {
            if (id != transaction.Id) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            transaction.ApplicationUserId = user.Id;

            ModelState.Remove("ApplicationUser");
            ModelState.Remove("Category");
            ModelState.Remove("Tags");

            if (ModelState.IsValid)
            {
                try
                {
                    // Weryfikacja czy użytkownik edytuje własną transakcję
                    var exists = await _context.Transactions.AnyAsync(t => t.Id == id && t.ApplicationUserId == user.Id);
                    if (!exists) return NotFound();

                    _context.Update(transaction);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!TransactionExists(transaction.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["CategoryId"] = new SelectList(_context.Categories.Where(c => c.ApplicationUserId == user.Id), "Id", "Name", transaction.CategoryId);
            return View(transaction);
        }

        // GET: Transactions/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var userId = GetCurrentUserId();
            var transaction = await _context.Transactions
                .Include(t => t.Category)
                .FirstOrDefaultAsync(m => m.Id == id && m.ApplicationUserId == userId);

            if (transaction == null) return NotFound();

            return View(transaction);
        }

        // POST: Transactions/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var userId = GetCurrentUserId();
            var transaction = await _context.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.ApplicationUserId == userId);

            if (transaction != null)
            {
                _context.Transactions.Remove(transaction);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        private bool TransactionExists(int id)
        {
            return _context.Transactions.Any(e => e.Id == id);
        }
    }
}