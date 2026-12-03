using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers
{
    [Authorize]
    public class PetsController(AppDbContext _context, IWebHostEnvironment env) : Controller
    {
        static readonly string[] AllowedExt = [".jpg", ".jpeg", ".png", ".webp"];
        const long MaxBytes = 2 * 1024 * 1024;

        string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        bool Staff => User.IsInRole("Admin") || User.IsInRole("Veteriner");

        IQueryable<Pet> Mine()
        {
            var q = _context.Pets.Include(p => p.Owner).AsQueryable();
            return Staff ? q : q.Where(p => p.OwnerId == Uid);
        }

        void Owners(string? sel = null)
        {
            var u = Staff ? _context.Users.AsQueryable() : _context.Users.Where(x => x.Id == Uid);
            ViewData["OwnerId"] = new SelectList(u.ToList(), "Id", "Email", sel ?? Uid);
        }

        async Task<string?> SavePhoto(IFormFile? f)
        {
            if (f == null || f.Length == 0) return null;
            var ext = Path.GetExtension(f.FileName).ToLowerInvariant();
            if (!AllowedExt.Contains(ext)) { ModelState.AddModelError("", "Fotoğraf jpg, png veya webp olmalıdır."); return null; }
            if (f.Length > MaxBytes) { ModelState.AddModelError("", "Fotoğraf en fazla 2 MB olabilir."); return null; }
            var dir = Path.Combine(env.WebRootPath, "uploads", "pets");
            Directory.CreateDirectory(dir);
            var name = Guid.NewGuid().ToString("N") + ext;
            await using var fs = System.IO.File.Create(Path.Combine(dir, name));
            await f.CopyToAsync(fs);
            return "/uploads/pets/" + name;
        }

        void DeletePhoto(string? path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("/uploads/pets/")) return;
            var full = Path.Combine(env.WebRootPath, "uploads", "pets", Path.GetFileName(path));
            if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
        }

        public async Task<IActionResult> Index() => View(await Mine().OrderBy(p => p.Name).ToListAsync());

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var p = await Mine().FirstOrDefaultAsync(x => x.Id == id);
            return p == null ? NotFound() : View(p);
        }

        public IActionResult Create() { Owners(); return View(new Pet { BirthDate = DateOnly.FromDateTime(DateTime.Today) }); }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("OwnerId,Name,Species,Breed,BirthDate,WeightKg")] Pet pet, IFormFile? photo)
        {
            if (!Staff) pet.OwnerId = Uid;
            ModelState.Remove(nameof(Pet.Owner));
            var path = await SavePhoto(photo);
            if (ModelState.IsValid)
            {
                pet.PhotoPath = path;
                _context.Add(pet);
                await _context.SaveChangesAsync();
                TempData["Ok"] = "Hayvan eklendi.";
                return RedirectToAction(nameof(Index));
            }
            DeletePhoto(path);
            Owners(pet.OwnerId);
            return View(pet);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var p = await Mine().FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            Owners(p.OwnerId);
            return View(p);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,OwnerId,Name,Species,Breed,BirthDate,WeightKg")] Pet form, IFormFile? photo)
        {
            if (id != form.Id) return NotFound();
            var p = await Mine().FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            ModelState.Remove(nameof(Pet.Owner));
            var path = await SavePhoto(photo);
            if (ModelState.IsValid)
            {
                p.Name = form.Name; p.Species = form.Species; p.Breed = form.Breed;
                p.BirthDate = form.BirthDate; p.WeightKg = form.WeightKg;
                if (Staff) p.OwnerId = form.OwnerId;
                if (path != null) { DeletePhoto(p.PhotoPath); p.PhotoPath = path; }
                await _context.SaveChangesAsync();
                TempData["Ok"] = "Hayvan güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            DeletePhoto(path);
            form.PhotoPath = p.PhotoPath;
            Owners(form.OwnerId);
            return View(form);
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var p = await Mine().FirstOrDefaultAsync(x => x.Id == id);
            return p == null ? NotFound() : View(p);
        }

        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var p = await Mine().FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();
            DeletePhoto(p.PhotoPath);
            _context.Pets.Remove(p);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
    }
}