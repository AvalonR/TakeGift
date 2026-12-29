using Microsoft.EntityFrameworkCore;
using TakeGift.Binding;
using TakeGift.Data;
using TakeGift.Filters;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "TakeGift.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    // The default is a session cookie; a persistent cookie avoids losing the token
    // when the browser is closed and reopened on an old form.
    options.Cookie.Expiration = TimeSpan.FromDays(7);
});
builder.Services.AddRazorPages()
    .AddMvcOptions(options =>
    {
        // Parse prices the same way regardless of the server's culture (see InvariantDecimalModelBinder).
        options.ModelBinderProviders.Insert(0, new InvariantDecimalModelBinderProvider());
        options.Filters.Add(new AntiforgeryFailureFilter());
    });
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")
                      ?? "Data Source=takegift.db"));

var app = builder.Build();

// Bring the database schema up to date on start, so a fresh clone runs with `dotnet run` alone.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();

/// <summary>Exposed so integration tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
