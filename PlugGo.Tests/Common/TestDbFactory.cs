using System;
using Microsoft.EntityFrameworkCore;
using PlugGo.Data;

namespace PlugGo.Tests.Common
{
    public static class TestDbFactory
    {
        public static ApplicationDbContext CreateDbContext(string? dbName = null)
        {
            dbName ??= Guid.NewGuid().ToString();

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            return new ApplicationDbContext(options);
        }
    }
}