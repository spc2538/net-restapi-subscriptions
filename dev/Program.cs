using NetRestApiSubscriptions.Data;
using NetRestApiSubscriptions.Models;
using NetRestApiSubscriptions.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Configuration;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.OpenApi.Models; // Swagger
using StackExchange.Redis; // Redis
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Serilog;
using Stripe;
using StripeTokenService = Stripe.TokenService;
using StripeSubscriptionService = Stripe.SubscriptionService;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("jwt"));
var conn = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(
    options => 
        options.UseMySql(conn, ServerVersion.AutoDetect(conn)
    )
);

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("Logs/app-log-.txt", rollingInterval: RollingInterval.Day)
    .WriteTo.File("Logs/subscription-log-.txt", 
        rollingInterval: RollingInterval.Day,
        restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information)
    .CreateLogger();

builder.Host.UseSerilog();
var stripeKey = builder.Configuration["Stripe:SecretKey"];
StripeConfiguration.ApiKey = stripeKey;

// Token Service
builder.Services.AddScoped<ITokenService, NetRestApiSubscriptions.Services.TokenService>();
// Redis Service
builder.Services.AddScoped<IRedisTokenStore, RedisTokenStore>();
// SMTP Service
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
// Subscription Service
builder.Services.AddScoped<ISubscriptionService, NetRestApiSubscriptions.Services.SubscriptionService>();
// Daily subscriptions checker
builder.Services.AddHostedService<SubscriptionActivationService>();

// Authentication - JWT Bearer
var jwtOptions = builder.Configuration.GetSection("jwt").Get<TokenSettings>();
var key = Encoding.UTF8.GetBytes(jwtOptions.Key);

builder.Services.AddAuthentication(options => {
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options => 
{
    options.RequireHttpsMetadata = true;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtOptions.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtOptions.Audience,
        ValidateLifetime = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.Sub,
        RoleClaimType = ClaimTypes.Role
    };

    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var redis = context.HttpContext.RequestServices.GetRequiredService<IRedisTokenStore>();
            var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

            if (string.IsNullOrEmpty(jti) || !await redis.IsAccessTokenValidAsync(jti))
            {
                context.Fail("Token not found or expired in Redis");
            }
        }
    };
});

// Swagger config
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "NetRestApiSubscriptions API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter 'Bearer {token}'"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Redis setup
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var config = builder.Configuration.GetConnectionString("Redis");
    if (string.IsNullOrEmpty(config))
        throw new Exception("Redis connection string is missing!");
    return ConnectionMultiplexer.Connect(config);
});


// builder.Services.AddControllers();
builder.Services.AddControllersWithViews();
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    string[] roles = ["Administrator", "Commoner"];

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    var adminEmail = "scp2538@gmail.com";
    var user = await userManager.FindByEmailAsync(adminEmail);
    if (user != null)
    {
        if (!await userManager.IsInRoleAsync(user, "Administrator"))
        {
            await userManager.AddToRoleAsync(user, "Administrator");
            Console.WriteLine($"User '{adminEmail}' promoted to Administrator.");
        }
        else
        {
            Console.WriteLine($"User '{adminEmail}' is already an Administrator.");
        }
    }
    else
    {
        Console.WriteLine($"No user found with email '{adminEmail}'.");
    }
}

// --- Redis connection test ---
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
    if (redis.IsConnected)
        logger.LogInformation("Redis connected successfully!");
    else
        logger.LogError("Redis connection failed!");

    var db = redis.GetDatabase();
    logger.LogInformation("Redis ping: {Ping} ms", db.Ping().TotalMilliseconds);
}

if(app.Environment.IsDevelopment()){
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultControllerRoute();

app.Run();
