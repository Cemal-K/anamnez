using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Anamnez.Web.Areas.Admin.Controllers;
using Anamnez.Web.Controllers;
using Anamnez.Web.Domain.Enums;
using Anamnez.Web.DTOs.Common;
using Anamnez.Web.Services.Implementations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Anamnez.Tests;

public sealed class FoundationTests
{
    [Fact]
    public void ApiEnvelope_OkAndFail_PreserveContractFields()
    {
        var ok = ApiEnvelope<int>.Ok(42, "Kayit bulundu");
        var fail = ApiEnvelope<int>.Fail("Gecersiz istek");

        Assert.True(ok.Success);
        Assert.Equal(42, ok.Data);
        Assert.Equal("Kayit bulundu", ok.Message);

        Assert.False(fail.Success);
        Assert.Equal(0, fail.Data);
        Assert.Equal("Gecersiz istek", fail.Message);
    }

    [Fact]
    public void SystemDateTimeProvider_ReturnsCurrentUtcAndValidLocalDate()
    {
        var beforeUtc = DateTime.UtcNow.AddSeconds(-2);
        var provider = new SystemDateTimeProvider();

        var actualUtc = provider.UtcNow;
        var todayLocal = provider.TodayLocal;

        Assert.InRange(actualUtc, beforeUtc, DateTime.UtcNow.AddSeconds(2));
        Assert.InRange(todayLocal.Year, 2025, 2100);
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending, "Bekliyor")]
    [InlineData(AppointmentStatus.Approved, "Onaylandı")]
    [InlineData(AppointmentStatus.Rejected, "Reddedildi")]
    [InlineData(AppointmentStatus.Completed, "Tamamlandı")]
    [InlineData(AppointmentStatus.Cancelled, "İptal Edildi")]
    public void AppointmentStatus_HasExpectedTurkishDisplayNames(AppointmentStatus status, string expectedLabel)
    {
        var member = typeof(AppointmentStatus).GetMember(status.ToString()).Single();
        var display = member.GetCustomAttribute<DisplayAttribute>();

        Assert.NotNull(display);
        Assert.Equal(expectedLabel, display.Name);
    }

    [Fact]
    public async Task Controllers_ReturnViewResultsAndCarryAdminAreaAttribute()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Anamnez.Web.Data.ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new Anamnez.Web.Data.ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        using var home = new HomeController(db);
        using var adminDashboard = new DashboardController(db);

        var homeResult = await home.Index(CancellationToken.None);
        var adminResult = await adminDashboard.Index(CancellationToken.None);
        var areaAttr = typeof(DashboardController).GetCustomAttribute<AreaAttribute>();

        Assert.IsType<ViewResult>(homeResult);
        Assert.IsType<ViewResult>(adminResult);
        Assert.NotNull(areaAttr);
        Assert.Equal("Admin", areaAttr.RouteValue);
    }
}
