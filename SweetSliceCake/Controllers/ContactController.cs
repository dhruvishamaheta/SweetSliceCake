using Microsoft.AspNetCore.Mvc;
using SweetSliceCake.Data;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers;

public class ContactController : Controller
{
    private readonly ApplicationDbContext _db;

    public ContactController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(string name, string email, string message)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(message))
        {
            ModelState.AddModelError(string.Empty, "All fields are required.");
            return View();
        }

        _db.ContactMessages.Add(new ContactMessage
        {
            Name = name,
            Email = email,
            Message = message,
            SentOn = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Thanks for contacting us. We will reply shortly.";
        return RedirectToAction(nameof(Index));
    }
}
