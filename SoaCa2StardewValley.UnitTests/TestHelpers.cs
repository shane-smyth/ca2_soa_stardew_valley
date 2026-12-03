using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SoaCa2StardewValley.Data;

namespace SoaCa2StardewValley.UnitTests;

/// <summary>
/// A throw-away database for one test. It uses SQLite in memory, so the real schema, relationships
/// and seed data (4 seasons, 26 crops) are all present, and nothing touches your stardew.db file.
/// The connection must stay open or the in-memory database disappears, hence IDisposable.
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;

        using var context = CreateContext();
        context.Database.EnsureCreated(); // builds the tables and inserts the HasData seed rows
    }

    /// <summary>A fresh context on the same database, so a test can check what was really saved.</summary>
    public AppDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}

public static class ControllerTestExtensions
{
    /// <summary>Makes the controller behave as if a logged-in user with this id made the request.</summary>
    public static T AsUser<T>(this T controller, string userId) where T : ControllerBase
    {
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "TestAuth");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        return controller;
    }
}

/// <summary>Small helpers that assert something and also hand the value back, so tests stay short.</summary>
public static class AssertEx
{
    /// <summary>Asserts the value is exactly of type T, then returns it as a T.</summary>
    public static T IsType<T>(object? value)
    {
        Assert.That(value, Is.TypeOf<T>());
        return (T)value!;
    }

    /// <summary>Asserts the sequence has exactly one item, then returns it.</summary>
    public static T Single<T>(IEnumerable<T> items)
    {
        var list = items.ToList();
        Assert.That(list, Has.Count.EqualTo(1));
        return list[0];
    }
}