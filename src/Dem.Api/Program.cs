using System.Text;
using System.IdentityModel.Tokens.Jwt;
using Dem.Anagrafiche;
using Dem.Api.Auth;
using Dem.Api.Endpoints;
using Dem.Api.Logs;
using Dem.Api.Errors;
using Dem.Infrastructure.Oracle;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Development.local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddJsonFile(
    Path.Combine(builder.Environment.ContentRootPath, "App_Data", "console-options.json"),
    optional: true,
    reloadOnChange: true);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddAnagrafiche();
builder.Services.AddUtenti();
builder.Services.AddMonitoraggio();
builder.Services.AddOracleInfrastructure(builder.Configuration);

var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
if (string.IsNullOrWhiteSpace(jwt.SecretKey))
{
    throw new InvalidOperationException("JwtSettings:SecretKey is missing.");
}

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<ApplicationLogService>();
builder.Services.AddSingleton<ILogMailTransport, SmtpLogMailTransport>();
builder.Services.AddHostedService<ConsoleLogLifetime>();
builder.Services.AddSingleton<Dem.Api.Options.ConsoleOptionsService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = string.IsNullOrWhiteSpace(jwt.Issuer) ? "CdtxConnect" : jwt.Issuer,
            ValidAudience = string.IsNullOrWhiteSpace(jwt.Audience) ? "CdtxConnectUsers" : jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(jwt.SecretKey)),
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.UniqueName,
        };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Accesso richiesto",
                    detail = "Sessione scaduta o assente.",
                }).ConfigureAwait(false);
            },
            OnForbidden = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return context.Response.WriteAsJsonAsync(new
                {
                    title = "Accesso non consentito",
                    detail = "Il tuo ruolo non può aprire questa sezione.",
                });
            },
        };
    });
builder.Services.AddAuthorization();

var origins = builder.Configuration.GetSection("Console:Origins").Get<string[]>() ?? ["http://localhost:3000"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("console", policy =>
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors("console");
app.UseMiddleware<ConsoleLogMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapCompanyEndpoints();
app.MapPlantEndpoints();
app.MapActorEndpoints();
app.MapDocumentTypeEndpoints();
app.MapActorPlantEndpoints();
app.MapUserEndpoints();
app.MapCatalogEndpoints();
app.MapLogEndpoints();
app.MapOptionsEndpoints();
app.MapMonitoringEndpoints();
app.MapJsonProfileEndpoints();

app.Run();

public partial class Program;
