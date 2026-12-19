using Market.API.Application.Common.Interfaces;
using Market.API.Application.PlatformPermissions;
using Market.API.Persistence.Permissions;
using Market.API.Application.Admin.Users;
using Market.API.Persistence.Data;
using Market.API.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;
namespace Market.API.Persistence
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration config)
        {
            services.AddDbContextPool<AppDbContext>(options =>
                options.UseSqlServer(
                    config.GetConnectionString("DefaultConnection"),
                    sql =>
                    {
                        sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                        sql.MigrationsHistoryTable("__EFMigrationsHistory", schema: "core");
                        sql.CommandTimeout(15);
                        sql.EnableRetryOnFailure(
                            maxRetryCount: 3,
                            maxRetryDelay: TimeSpan.FromSeconds(5),
                            errorNumbersToAdd: null);
                    }));
            services.AddScoped<IIdentityService, IdentityService>();
            services.AddScoped<IDataService, DataService>();
            services.AddHttpContextAccessor();
            services.AddScoped<IAdminUserService, AdminUserService>();
            services.AddMemoryCache();
            services.AddScoped<IPermissionService, PlatformPermissionService>();
            services.AddScoped<IPlatformPermissionManagementService, PlatformPermissionService>();
            services.AddScoped<IPlatformPermissionSeeder, PlatformPermissionSeeder>();
            return services;
        }
    }
}
