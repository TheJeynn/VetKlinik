using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

public record RevenueRow(string Service, int Count, decimal Total);
public record VetRow(string Vet, int Count, int Pending, decimal Total);
public record UserRow(string Id, string FullName, string Email, string Role);

[Authorize(Roles = "Admin")]
public class AdminController(AppDbContext db, UserManager<ApplicationUser> um) : Controller
{
    static bool Paid(AppointmentStatus s) => s == AppointmentStatus.Onaylandi || s == AppointmentStatus.Tamamlandi;

    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        ViewBag.Users = await db.Users.CountAsync();
        ViewBag.Pets = await db.Pets.CountAsync();
        ViewBag.Pending = await db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Bekliyor);
        ViewBag.Today = await db.Appointments.CountAsync(a => a.Start >= today && a.Start < today.AddDays(1));
        ViewBag.ActiveVets = await db.Vets.CountAsync(v => v.IsActive);

        // SQLite decimal toplamayi desteklemedigi icin gruplama bellekte yapilir
        var all = await db.Appointments.Select(a => new { Service = a.ClinicService.Name, Vet = a.Vet.FullName, a.Status, a.Price }).ToListAsync();
        var rev = all.Where(x => Paid(x.Status)).GroupBy(x => x.Service)
            .Select(g => new RevenueRow(g.Key, g.Count(), g.Sum(x => x.Price))).OrderByDescending(r => r.Total).ToList();
        ViewBag.Total = rev.Sum(r => r.Total);
        ViewBag.VetRows = all.GroupBy(x => x.Vet)
            .Select(g => new VetRow(g.Key, g.Count(), g.Count(x => x.Status == AppointmentStatus.Bekliyor), g.Where(x => Paid(x.Status)).Sum(x => x.Price)))
            .OrderByDescending(r => r.Total).ToList();
        ViewBag.Recent = await db.Appointments.Include(a => a.Pet).Include(a => a.ClinicService)
            .OrderByDescending(a => a.Start).Take(8).ToListAsync();
        return View(rev);
    }

    // ---------- Kullanicilar ----------
    public async Task<IActionResult> Users()
    {
        var list = new List<UserRow>();
        foreach (var u in await db.Users.OrderBy(u => u.Email).ToListAsync())
            list.Add(new UserRow(u.Id, u.FullName, u.Email ?? "", (await um.GetRolesAsync(u)).FirstOrDefault() ?? "-"));
        return View(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(string id, string role)
    {
        if (!new[] { "Admin", "Veteriner", "Uye" }.Contains(role)) return BadRequest();
        var u = await um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (u.Id == um.GetUserId(User)) { TempData["Error"] = "Kendi rolünüzü değiştiremezsiniz."; return RedirectToAction(nameof(Users)); }
        await um.RemoveFromRolesAsync(u, await um.GetRolesAsync(u));
        await um.AddToRoleAsync(u, role);
        TempData["Ok"] = $"{u.Email} kullanıcısının rolü {role} olarak güncellendi.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, string newPassword)
    {
        var u = await um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 3) { TempData["Error"] = "Parola en az 3 karakter olmalı."; return RedirectToAction(nameof(Users)); }
        var token = await um.GeneratePasswordResetTokenAsync(u);
        var r = await um.ResetPasswordAsync(u, token, newPassword);
        if (r.Succeeded) TempData["Ok"] = $"{u.Email} parolası sıfırlandı.";
        else TempData["Error"] = string.Join(" ", r.Errors.Select(e => e.Description));
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var u = await um.FindByIdAsync(id);
        if (u == null) return NotFound();
        if (u.Id == um.GetUserId(User)) { TempData["Error"] = "Kendi hesabınızı silemezsiniz."; return RedirectToAction(nameof(Users)); }
        foreach (var v in db.Vets.Where(v => v.UserId == id)) v.UserId = null;
        await db.SaveChangesAsync();
        await um.DeleteAsync(u);
        TempData["Ok"] = "Kullanıcı silindi.";
        return RedirectToAction(nameof(Users));
    }

    // ---------- Doktorlar ----------
    public async Task<IActionResult> Doctors()
    {
        ViewBag.Counts = await db.Appointments.GroupBy(a => a.VetId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return View(await db.Vets.Include(v => v.Clinic).Include(v => v.User).Include(v => v.Services).Include(v => v.Availabilities)
            .OrderByDescending(v => v.IsActive).ThenBy(v => v.FullName).ToListAsync());
    }

    void DoctorLists(int[]? selected = null)
    {
        ViewBag.Clinics = new SelectList(db.Clinics.ToList(), "Id", "Name");
        var services = db.ClinicServices.OrderBy(s => s.Name).ToList();
        ViewBag.AllServices = services;
        ViewBag.Selected = selected ?? services.Select(s => s.Id).ToArray();
    }

    public IActionResult CreateDoctor()
    {
        DoctorLists();
        return View(new DoctorVM { ClinicId = db.Clinics.Select(c => c.Id).FirstOrDefault() });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateDoctor(DoctorVM m, int[] serviceIds)
    {
        if (await um.FindByEmailAsync(m.Email) != null) ModelState.AddModelError(nameof(m.Email), "Bu e-posta zaten kayıtlı.");
        if (!ModelState.IsValid) { DoctorLists(serviceIds); return View(m); }

        var u = new ApplicationUser { UserName = m.Email, Email = m.Email, FullName = m.FullName, EmailConfirmed = true };
        var r = await um.CreateAsync(u, m.Password);
        if (!r.Succeeded)
        {
            foreach (var e in r.Errors) ModelState.AddModelError("", e.Description);
            DoctorLists(serviceIds); return View(m);
        }
        await um.AddToRoleAsync(u, "Veteriner");

        var vet = new Vet { ClinicId = m.ClinicId, FullName = m.FullName, Specialties = m.Specialties, UserId = u.Id, IsActive = true };
        vet.Services = await db.ClinicServices.Where(s => serviceIds.Contains(s.Id)).ToListAsync();
        if (m.DefaultHours)
            vet.Availabilities = Enumerable.Range(1, 5).Select(d => new VetAvailability { Day = (DayOfWeek)d, Start = new TimeOnly(9, 0), End = new TimeOnly(17, 0) }).ToList();
        db.Vets.Add(vet);
        await db.SaveChangesAsync();
        TempData["Ok"] = $"{m.FullName} eklendi. Giriş: {m.Email}";
        return RedirectToAction(nameof(Doctors));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDoctor(int id)
    {
        var v = await db.Vets.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        v.IsActive = !v.IsActive;
        var msg = "";
        if (!v.IsActive)
        {
            var pend = await db.Appointments.Where(a => a.VetId == id && a.Status == AppointmentStatus.Bekliyor && a.Start > DateTime.Now).ToListAsync();
            foreach (var a in pend) { a.Status = AppointmentStatus.Reddedildi; a.RejectReason = "Veteriner artık hizmet vermiyor."; }
            msg = $" {pend.Count} bekleyen randevu reddedildi.";
        }
        if (v.User != null && v.User.Id != um.GetUserId(User))
        {
            await um.SetLockoutEnabledAsync(v.User, true);
            await um.SetLockoutEndDateAsync(v.User, v.IsActive ? null : DateTimeOffset.MaxValue);
        }
        await db.SaveChangesAsync();
        TempData["Ok"] = $"{v.FullName} {(v.IsActive ? "aktif" : "pasif")} yapıldı.{msg}";
        return RedirectToAction(nameof(Doctors));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDoctor(int id)
    {
        if (await db.Appointments.AnyAsync(a => a.VetId == id))
        { TempData["Error"] = "Randevu geçmişi olan doktor silinemez; bunun yerine pasif yapın."; return RedirectToAction(nameof(Doctors)); }
        var v = await db.Vets.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (v == null) return NotFound();
        var u = v.User;
        db.Vets.Remove(v);
        await db.SaveChangesAsync();
        if (u != null && u.Id != um.GetUserId(User)) await um.DeleteAsync(u);
        TempData["Ok"] = "Doktor ve giriş hesabı silindi.";
        return RedirectToAction(nameof(Doctors));
    }
}