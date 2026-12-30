using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Pagos;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// ---------- Servicios que la aplicación va a usar ----------
builder.Services.AddRazorPages();

// La base es un archivo. Si la ruta es relativa, la ubicamos en la carpeta del proyecto.
var conexion = new SqliteConnectionStringBuilder(
    builder.Configuration.GetConnectionString("Tienda")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Tienda en la configuración."));
conexion.DataSource = Path.Combine(builder.Environment.ContentRootPath, conexion.DataSource);

builder.Services.AddDbContext<TiendaContext>(opciones =>
    opciones.UseSqlite(conexion.ConnectionString));

// Carrito: se crea uno por cada pedido del navegador ("Scoped").
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CarritoService>();

// Pagos: las claves llegan desde user-secrets, en la sección "MercadoPago".
builder.Services.Configure<MercadoPagoOpciones>(builder.Configuration.GetSection("MercadoPago"));
builder.Services.PostConfigure<MercadoPagoOpciones>(opciones =>
{
    // Al ejecutar con un túnel de desarrollo, Visual Studio informa la dirección pública acá.
    if (string.IsNullOrWhiteSpace(opciones.UrlPublica))
        opciones.UrlPublica = builder.Configuration["VS_TUNNEL_URL"];
});
builder.Services.AddHttpClient<MercadoPagoClient>((servicios, http) =>
{
    http.BaseAddress = new Uri(servicios.GetRequiredService<IOptions<MercadoPagoOpciones>>().Value.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddScoped<PedidoService>();

var app = builder.Build();

// ---------- Base de datos (solo en desarrollo) ----------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TiendaContext>();
    await db.Database.MigrateAsync();          // crea o actualiza las tablas
    await DatosDeEjemplo.CargarAsync(db);      // carga productos si está vacía
}

// ---------- Pasos por los que pasa cada pedido del navegador ----------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// Si una dirección no existe, muestra nuestra página en lugar de una vacía.
app.UseStatusCodePagesWithReExecute("/Estado/{0}");

app.UseHttpsRedirection();

// Formato argentino para precios y fechas: $ 12.500,00
app.UseRequestLocalization("es-AR");

app.UseRouting();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapWebhookMercadoPago();

app.Run();
