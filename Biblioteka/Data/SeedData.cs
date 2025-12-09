using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Biblioteka.Models;

namespace Biblioteka.Data
{
    public static class SeedData
    {
        public static async Task EnsureSeedDataAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var provider = scope.ServiceProvider;

            var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
            var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData");

            string[] roles = new[] { "Admin", "Employee" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var r = new IdentityRole(role);
                    var res = await roleManager.CreateAsync(r);
                    if (!res.Succeeded) logger.LogWarning("Failed to create role {Role}: {Errors}", role, string.Join(", ", res));
                }
            }

            // Admin user
            var adminEmail = "admin@local";
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin == null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FirstName = "System",
                    LastName = "Administrator",
                    EmailConfirmed = true
                };
                var createRes = await userManager.CreateAsync(admin, "Admin123!");
                if (!createRes.Succeeded) logger.LogWarning("Could not create admin: {Errors}", string.Join(", ", createRes));
                else await userManager.AddToRoleAsync(admin, "Admin");
            }
            else
            {
                if (!await userManager.IsInRoleAsync(admin, "Admin")) await userManager.AddToRoleAsync(admin, "Admin");
            }

            // Employee user
            var empEmail = "employee@local";
            var emp = await userManager.FindByEmailAsync(empEmail);
            if (emp == null)
            {
                emp = new ApplicationUser
                {
                    UserName = empEmail,
                    Email = empEmail,
                    FirstName = "Jan",
                    LastName = "Pracownik",
                    EmailConfirmed = true
                };
                var createRes = await userManager.CreateAsync(emp, "Employee123!");
                if (!createRes.Succeeded) logger.LogWarning("Could not create employee: {Errors}", string.Join(", ", createRes));
                else await userManager.AddToRoleAsync(emp, "Employee");
            }
            else
            {
                if (!await userManager.IsInRoleAsync(emp, "Employee")) await userManager.AddToRoleAsync(emp, "Employee");
            }

            logger.LogInformation("SeedData finished.");
        }
    }
}
