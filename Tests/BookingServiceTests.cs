using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using Xunit;

namespace VetKlinik.Tests;

public class BookingServiceTests : IDisposable
{
    readonly SqliteConnection conn;
    readonly AppDbContext db;
    readonly BookingService booking;
    readonly int vetId, serviceId, otherServiceId, petId;
    readonly string ownerId;
    readonly DateTime monday;

    public BookingServiceTests()
    {
        conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        db.Database.EnsureCreated();

        var muayene = new ClinicService { Name = "Muayene", DurationMinutes = 30, Price = 500 };
        var kisir = new ClinicService { Name = "Kisirlastirma", DurationMinutes = 90, Price = 2500 };
        var clinic = new Clinic { Name = "Test Klinik", Address = "Adres" };
        clinic.Services.AddRange([muayene, kisir]);
        var vet = new Vet { FullName = "Dr. Test", Services = [muayene] };   // yalnizca muayene verir
        vet.Availabilities.Add(new VetAvailability { Day = DayOfWeek.Monday, Start = new TimeOnly(9, 0), End = new TimeOnly(17, 0) });
        clinic.Vets.Add(vet);
        db.Clinics.Add(clinic);
        var user = new ApplicationUser { UserName = "u@x.com", Email = "u@x.com", FullName = "Uye" };
        db.Users.Add(user);
        db.SaveChanges();
        var pet = new Pet { OwnerId = user.Id, Name = "Pamuk", Species = "Kedi", BirthDate = new DateOnly(2020, 1, 1), WeightKg = 4 };
        db.Pets.Add(pet);
        db.SaveChanges();

        vetId = vet.Id; serviceId = muayene.Id; otherServiceId = kisir.Id; petId = pet.Id; ownerId = user.Id;
        booking = new BookingService(db);
        var d = DateTime.Today.AddDays(7);
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        monday = d;
    }

    public void Dispose() { db.Dispose(); conn.Dispose(); }

    [Fact]
    public async Task Uygun_Saat_Hata_Vermez() =>
        Assert.Null(await booking.CheckAsync(vetId, serviceId, monday.AddHours(10)));

    [Fact]
    public async Task Cakisan_Randevu_Reddedilir()
    {
        var ok = await booking.CreateAppointmentAsync(ownerId, petId, serviceId, vetId, monday.AddHours(10));
        Assert.True(ok.Ok);
        var reason = await booking.CheckAsync(vetId, serviceId, monday.AddHours(10).AddMinutes(15));
        Assert.NotNull(reason);
        Assert.Contains("başka randevusu", reason);
    }

    [Fact]
    public async Task Ardisik_Randevu_Cakismaz()
    {
        await booking.CreateAppointmentAsync(ownerId, petId, serviceId, vetId, monday.AddHours(10));
        Assert.Null(await booking.CheckAsync(vetId, serviceId, monday.AddHours(10).AddMinutes(30)));
    }

    [Fact]
    public async Task Calisma_Saati_Disi_Reddedilir() =>
        Assert.NotNull(await booking.CheckAsync(vetId, serviceId, monday.AddHours(8)));

    [Fact]
    public async Task Gecmis_Tarih_Reddedilir() =>
        Assert.NotNull(await booking.CheckAsync(vetId, serviceId, DateTime.Today.AddDays(-1).AddHours(10)));

    [Fact]
    public async Task Hekimin_Vermedigi_Hizmet_Reddedilir() =>
        Assert.NotNull(await booking.CheckAsync(vetId, otherServiceId, monday.AddHours(10)));

    [Fact]
    public async Task Hekim_Musait_Degilse_Reddedilir() =>
        Assert.NotNull(await booking.CheckAsync(vetId, serviceId, monday.AddDays(1).AddHours(10)));   // sali: musaitlik yok

    [Fact]
    public async Task Baskasinin_Hayvanina_Randevu_Alinamaz()
    {
        var r = await booking.CreateAppointmentAsync("baska-kullanici", petId, serviceId, vetId, monday.AddHours(11));
        Assert.False(r.Ok);
    }

    [Fact]
    public async Task Dolu_Saat_Bos_Saat_Listesinde_Yok()
    {
        await booking.CreateAppointmentAsync(ownerId, petId, serviceId, vetId, monday.AddHours(10));
        var slots = await booking.GetAvailableSlotsAsync(serviceId, DateOnly.FromDateTime(monday));
        Assert.DoesNotContain(slots, s => s.Start == monday.AddHours(10));
        Assert.Contains(slots, s => s.Start == monday.AddHours(10).AddMinutes(30));
    }
}