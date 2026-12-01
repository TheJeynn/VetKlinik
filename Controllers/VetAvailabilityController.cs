using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

[Authorize(Roles = "Admin")]
public class VetAvailabilityController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(int vetId)
    {
        var vet = await db.Vets.Include(v => v.Availabilities).FirstOrDefaultAsync(v => v.Id == vetId);
        return vet == null ? NotFound() : View(vet);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int vetId, DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        if (!await db.Vets.AnyAsync(v => v.Id == vetId)) return NotFound();
        if (end <= start) { TempData["Error"] = "Bitiş saati başlangıçtan sonra olmalı."; return RedirectToAction(nameof(Index), new { vetId }); }

        var sameDay = await db.VetAvailabilities.Where(a => a.VetId == vetId && a.Day == day).ToListAsync();
        if (sameDay.Any(a => start < a.End && end > a.Start))
        { TempData["Error"] = "Bu aralık aynı günde mevcut bir müsaitlikle çakışıyor."; return RedirectToAction(nameof(Index), new { vetId }); }

        db.VetAvailabilities.Add(new VetAvailability { VetId = vetId, Day = day, Start = start, End = end });
        await db.SaveChangesAsync();
        TempData["Ok"] = "Müsaitlik eklendi.";
        return RedirectToAction(nameof(Index), new { vetId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int vetId)
    {
        var a = await db.VetAvailabilities.FirstOrDefaultAsync(x => x.Id == id && x.VetId == vetId);
        if (a == null) return NotFound();
        db.VetAvailabilities.Remove(a);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index), new { vetId });
    }
}