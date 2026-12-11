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
        builder.Configuration.GetConnectionString("SistemaEnsalamentoConnection")
    ));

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
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseCors("SistemaEnsalamento");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapHub<AvisosHub>("/hubs/avisos");
app.MapHub<AvisosHub>("/hubs/mural");

app.Run();
