using System.ComponentModel.DataAnnotations;
namespace VetKlinik.Models;

public class DoctorVM
{
    [Required(ErrorMessage = "Ad soyad gerekli"), StringLength(100), Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = "";
    [StringLength(200), Display(Name = "Uzmanlık Alanları")]
    public string? Specialties { get; set; }
    [Required(ErrorMessage = "E-posta gerekli"), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin"), Display(Name = "E-posta (giriş hesabı)")]
    public string Email { get; set; } = "";
    [Required(ErrorMessage = "Parola gerekli"), StringLength(100, MinimumLength = 3, ErrorMessage = "Parola en az 3 karakter olmalı"), Display(Name = "Parola")]
    public string Password { get; set; } = "";
    [Display(Name = "Klinik")]
    public int ClinicId { get; set; }
    [Display(Name = "Hafta içi 09:00-17:00 müsaitlik tanımla")]
    public bool DefaultHours { get; set; } = true;
}