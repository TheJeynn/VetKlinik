using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

[Authorize]
public class VetsController(AppDbContext db) : Controller
{
    IQueryable<Vet> Full() => db.Vets.Include(v => v.Clinic).Include(v => v.User)
        .Include(v => v.Services).Include(v => v.Availabilities);

    void Lists(Vet? v = null, int[]? selected = null)
    {
        ViewData["ClinicId"] = new SelectList(db.Clinics.ToList(), "Id", "Name", v?.ClinicId);
        ViewData["UserId"] = new SelectList(db.Users.OrderBy(u => u.Email).ToList(), "Id", "Email", v?.UserId);
        ViewBag.AllServices = db.ClinicServices.OrderBy(s => s.Name).ToList();
        ViewBag.Selected = selected ?? v?.Services.Select(s => s.Id).ToArray() ?? Array.Empty<int>();
    }

    public async Task<IActionResult> Index() => View(await Full().OrderBy(v => v.FullName).ToListAsync());

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var v = await Full().FirstOrDefaultAsync(x => x.Id == id);
        return v == null ? NotFound() : View(v);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Create() { Lists(); return View(new Vet()); }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([Bind("ClinicId,FullName,Specialties,UserId")] Vet vet, int[] serviceIds)
    {
        ModelState.Remove(nameof(Vet.Clinic)); ModelState.Remove(nameof(Vet.User));
        if (string.IsNullOrWhiteSpace(vet.UserId)) vet.UserId = null;
        if (ModelState.IsValid)
        {
            vet.Services = await db.ClinicServices.Where(s => serviceIds.Contains(s.Id)).ToListAsync();
            db.Add(vet);
            await db.SaveChangesAsync();
            TempData["Ok"] = "Veteriner eklendi. Müsaitlik saatlerini tanımlamayı unutmayın.";
            return RedirectToAction(nameof(Index));
        }
        Lists(vet, serviceIds);
        return View(vet);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var v = await Full().FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        Lists(v);
        return View(v);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id, [Bind("Id,ClinicId,FullName,Specialties,UserId")] Vet form, int[] serviceIds)
    {
        if (id != form.Id) return NotFound();
        var v = await db.Vets.Include(x => x.Services).FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        ModelState.Remove(nameof(Vet.Clinic)); ModelState.Remove(nameof(Vet.User));
        if (ModelState.IsValid)
        {
            v.ClinicId = form.ClinicId; v.FullName = form.FullName; v.Specialties = form.Specialties;
            v.UserId = string.IsNullOrWhiteSpace(form.UserId) ? null : form.UserId;
            v.Services.Clear();
            foreach (var s in await db.ClinicServices.Where(s => serviceIds.Contains(s.Id)).ToListAsync()) v.Services.Add(s);
            await db.SaveChangesAsync();
            TempData["Ok"] = "Veteriner güncellendi.";
            return RedirectToAction(nameof(Index));
        }
        Lists(form, serviceIds);
        return View(form);
    }

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var v = await Full().FirstOrDefaultAsync(x => x.Id == id);
        return v == null ? NotFound() : View(v);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        if (await db.Appointments.AnyAsync(a => a.VetId == id))
        {
            TempData["Error"] = "Randevusu bulunan veteriner silinemez.";
            return RedirectToAction(nameof(Index));
        }
        var v = await db.Vets.FindAsync(id);
        if (v != null) { db.Vets.Remove(v); await db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }
}