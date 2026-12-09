using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using WebTodoList.Data;
using WebTodoList.Data.Identity;
using WebTodoList.Data.Location;
using WebTodoList.Models.Novaposhta;

var builder = WebApplication.CreateBuilder(args);

string strConn = builder.Configuration.GetConnectionString("MyConnectionTodoList");
builder.Services.AddDbContext<AppTodoDbContext>(opt =>
    opt.UseNpgsql(strConn));

builder.Services.AddIdentity<UserEntity, RoleEntity>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
    options.Password.RequiredUniqueChars = 1;
})
    .AddEntityFrameworkStores<AppTodoDbContext>()
    .AddDefaultTokenProviders();

// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using(var scope = app.Services.CreateScope())
{
    var userManager = scope.ServiceProvider
        .GetService<UserManager<UserEntity>>();

    var roleManager = scope.ServiceProvider
        .GetService<RoleManager<RoleEntity>>();

    var dbContext = scope.ServiceProvider.GetService<AppTodoDbContext>();
    
    if(roleManager.Roles.Any() == false)
    {
        string[] roles = { "Admin", "User" };
        foreach (string name in roles)
        {
            RoleEntity role = new RoleEntity
            {
                Name = name
            };
            var result = await roleManager.CreateAsync(role);
            if (result.Succeeded)
                Console.WriteLine($"--Роль {name} успішно створено--");
            else
                Console.WriteLine($"!!!Помилка створення ролі {name}!!!");
        }
    }

    if (!userManager.Users.Any())
    {
        // Створюємо адміністратора
        var adminUser = new UserEntity
        {
            UserName = "admin@gmail.com",
            Email = "admin@gmail.com",
            EmailConfirmed = true // Одразу підтверджуємо пошту, щоб не було проблем із входом
        };

        var result = await userManager.CreateAsync(adminUser, "Admin123!");

        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(adminUser, "Admin");

            Console.WriteLine($"--Користувача {adminUser.Email} успішно створено з роллю Admin--");
        }
        else
        {
            Console.WriteLine($"!!!Помилка створення користувача {adminUser.Email}!!!");
        }

        // Створюємо звичайного користувача
        var regularUser = new UserEntity
        {
            UserName = "user@gmail.com",
            Email = "user@gmail.com",
            EmailConfirmed = true
        };

        var userResult = await userManager.CreateAsync(regularUser, "User123!");

        if (userResult.Succeeded)
        {
            await userManager.AddToRoleAsync(regularUser, "User");

            Console.WriteLine($"--Користувача {regularUser.Email} успішно створено з роллю User--");
        }
        else
        {
            Console.WriteLine($"!!!Помилка створення користувача {regularUser.Email}!!!");
        }
    }

    const string apiKey = "27e98316d8976226c4d4185fa2650f10";
    const string url = "https://api.novaposhta.ua/v2.0/json/";
    if(dbContext.Areas.Any()==false)
    {
        //відправляємо запит на нову пошту по областях
        // Формуємо тіло запиту
        var requestData = new
        {
            apiKey = apiKey,
            modelName = "AddressGeneral",
            calledMethod = "getSettlementAreas",
            methodProperties = new
            {
                Ref = ""
            }
        };
        string json = JsonConvert.SerializeObject(requestData);
        var content = new StringContent(
            json,
            Encoding.UTF8,
            "applicaction/json"
        );
        using HttpClient client = new HttpClient();

        var resp = await client.PostAsync(url, content);
        resp.EnsureSuccessStatusCode();
        var stringResult = await resp.Content.ReadAsStringAsync();

        var myResult = JsonConvert.DeserializeObject<NovaPoshtaResponse<SettlementArea>>(stringResult);
        //Console.WriteLine($"-- -- {myResult.Success}");
        if(myResult.Success)
        {
            int count = 0;
            foreach(var item in myResult.Data)
            {
                AreaEntity area = new AreaEntity();
                area.Name = item.Description;
                area.Ref = Guid.Parse(item.Ref);
                dbContext.Areas.Add(area);
                dbContext.SaveChanges();
                count++;
            }
            Console.WriteLine("Провели seed для обастей " + count);
        }
    }
}

app.Run();
