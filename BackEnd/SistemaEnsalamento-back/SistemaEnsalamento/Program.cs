using SistemaEnsalamento.Data;
using SistemaEnsalamento.Hubs;
using SistemaEnsalamento.Services;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler =
            ReferenceHandler.IgnoreCycles;
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle

builder.Services.AddDbContext<SistemaEnsalamentoDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("SistemaEnsalamentoConnection"),
        sqlServerOptions => sqlServerOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null)));

builder.Services.AddScoped<IAlocacaoService, AlocacaoService>();
builder.Services.AddScoped<IAutoAlocacaoService, AutoAlocacaoService>();
builder.Services.AddScoped<IAvisosRealtimeService, AvisosRealtimeService>();
builder.Services.AddSignalR();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options =>
{
    options.AddPolicy("SistemaEnsalamento", policy =>
    {
        policy
            .WithOrigins(
                "http://127.0.0.1:5500",
                "http://localhost:5500",
                "https://127.0.0.1:5500",
                "https://localhost:5500")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

app.UseRouting();
app.UseCors("SistemaEnsalamento");
app.UseHttpsRedirection();
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.ContentType = "application/json";

        var exceptionFeature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var exception = exceptionFeature?.Error;
        var sqlException = exception as Microsoft.Data.SqlClient.SqlException
            ?? exception?.InnerException as Microsoft.Data.SqlClient.SqlException;

        if (sqlException is not null)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsJsonAsync(new
            {
                mensagem = "O banco de dados EnsalamentoDB esta indisponivel ou o usuario SQL nao possui acesso.",
                sqlErrorNumber = sqlException.Number
            });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            mensagem = "Ocorreu um erro interno ao processar a requisicao."
        });
    });
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();

app.MapControllers();
app.MapHub<AvisosHub>("/hubs/avisos");
app.MapHub<AvisosHub>("/hubs/mural");

app.Run();
