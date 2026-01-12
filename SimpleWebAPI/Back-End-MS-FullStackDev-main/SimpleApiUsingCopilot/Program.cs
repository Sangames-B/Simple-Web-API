using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);

// Add Swagger services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "User API",
        Version = "v1"
    });
});

builder.Services.AddAuthentication("Bearer")
    .AddJwtBearer("Bearer", options =>
    {
        options.Authority = "https://localhost:7067/swagger/index.html"; // Replace with your actual authority
        options.TokenValidationParameters = new()
        {
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Enable Swagger in development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use(async (context, next) =>
{
    Console.WriteLine($"Request: {context.Request.Method} {context.Request.Path}");
    await next();
    Console.WriteLine($"Response: {context.Response.StatusCode}");
});

app.UseAuthentication();
app.UseAuthorization();

var users = new List<User>();
var nextId = 1;

app.MapGet("/secure", (HttpContext context) =>
{
    return Results.Ok("You are authenticated!");
})
.RequireAuthorization()
.WithName("SecureEndpoint")
.WithOpenApi();

app.MapGet("/", () => Results.Redirect("/swagger"));

// GET all users
app.MapGet("/users", () =>
{
    return Results.Ok(users);
})
.WithName("GetAllUsers")
.WithOpenApi();


// GET user by ID
app.MapGet("/users/{id:int}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    return user is not null ? Results.Ok(user) : Results.NotFound();
})
.WithName("GetUserById")
.WithOpenApi();

// POST create new user with validation
app.MapPost("/users", (User newUser) =>
{
    var validationResults = ValidationHelper.ValidateModel(newUser);
    if (validationResults.Any())
        return Results.BadRequest(validationResults);

    newUser.Id = nextId++;
    users.Add(newUser);
    return Results.Created($"/users/{newUser.Id}", newUser);
})
.WithName("CreateUser")
.WithOpenApi();

// PUT update user with validation
app.MapPut("/users/{id:int}", (int id, User updatedUser) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound();

    var validationResults = ValidationHelper.ValidateModel(updatedUser);
    if (validationResults.Any())
        return Results.BadRequest(validationResults);

    user.Name = updatedUser.Name;
    user.Email = updatedUser.Email;

    return Results.NoContent();
})
.WithName("UpdateUser")
.WithOpenApi();

// DELETE user
app.MapDelete("/users/{id:int}", (int id) =>
{
    var user = users.FirstOrDefault(u => u.Id == id);
    if (user is null) return Results.NotFound();

    users.Remove(user);
    return Results.NoContent();
})
.WithName("DeleteUser")
.WithOpenApi();

app.Run();

public class User
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 50 characters")]
    public string Name { get; set; }

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email format")]
    public string Email { get; set; }
}

public static class ValidationHelper
{
    public static List<string> ValidateModel<T>(T model)
    {
        var context = new ValidationContext(model, serviceProvider: null, items: null);
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, context, results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage).ToList();
    }
}


