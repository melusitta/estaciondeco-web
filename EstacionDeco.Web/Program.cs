using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Envios;
using EstacionDeco.Web.Pagos;
using EstacionDeco.Web.Panel;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// ---------- Servicios que la aplicación va a usar ----------
builder.Services.AddRazorPages(opciones =>
{
    // Todo lo que está en Pages/Admin pide iniciar sesión, incluso las páginas que se agreguen después.
    opciones.Conventions.AuthorizeFolder("/Admin");
    opciones.Conventions.AllowAnonymousToPage("/Admin/Ingresar");
})
.AddMvcOptions(opciones =>
{
    // Mensajes en castellano cuando llega texto donde va un número.
    var mensajes = opciones.ModelBindingMessageProvider;
    mensajes.SetValueMustBeANumberAccessor(_ => "Escribí un número.");
    mensajes.SetAttemptedValueIsInvalidAccessor((_, _) => "Revisá este valor.");
    mensajes.SetValueMustNotBeNullAccessor(_ => "Completá este dato.");
});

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

// Entregas: los precios de prueba existen solo en desarrollo. Publicada, la tienda no los usa nunca.
if (builder.Environment.IsDevelopment()) builder.Services.AddSingleton<ICotizador, CotizadorDePrueba>();
else builder.Services.AddSingleton<ICotizador, SinCotizador>();
builder.Services.AddScoped<EntregaService>();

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

// ---------- Panel ----------
// Identity guarda las contraseñas cifradas de forma irreversible y cuenta los intentos fallidos.
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddIdentityCore<IdentityUser>(opciones =>
    {
        // Una contraseña larga es mejor que una corta con símbolos difíciles de recordar.
        opciones.Password.RequiredLength = CuentaAdmin.LargoMinimo;
        opciones.Password.RequireDigit = false;
        opciones.Password.RequireLowercase = false;
        opciones.Password.RequireUppercase = false;
        opciones.Password.RequireNonAlphanumeric = false;
        opciones.User.RequireUniqueEmail = true;
        opciones.Lockout.MaxFailedAccessAttempts = 5;
        opciones.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<TiendaContext>()
    .AddErrorDescriber<ErroresEnCastellano>()
    .AddSignInManager();
builder.Services.ConfigureApplicationCookie(opciones =>
{
    opciones.Cookie.Name = "panel";
    opciones.LoginPath = "/admin/ingresar";
    opciones.AccessDeniedPath = "/admin/ingresar";
    opciones.ReturnUrlParameter = "volver";
    opciones.ExpireTimeSpan = TimeSpan.FromDays(14);
});
builder.Services.AddAuthorization();
builder.Services.AddScoped<ProductosAdminService>();
builder.Services.AddSingleton<FotosService>();

var app = builder.Build();

// ---------- Base de datos (solo en desarrollo) ----------
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TiendaContext>();
    await db.Database.MigrateAsync();          // crea o actualiza las tablas
    await DatosDeEjemplo.CargarAsync(db);      // carga productos si está vacía
    await CuentaAdmin.CrearSiFaltaAsync(scope.ServiceProvider);
}

// "dotnet run -- --restablecer-clave" cambia la contraseña olvidada y termina, sin abrir la tienda.
if (args.Contains("--restablecer-clave"))
{
    using var scope = app.Services.CreateScope();
    Environment.ExitCode = await CuentaAdmin.RestablecerAsync(scope.ServiceProvider) ? 0 : 1;
    return;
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

// Fotos cargadas desde el panel. Su nombre nunca se repite, así que el navegador puede guardarlas.
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(app.Services.GetRequiredService<FotosService>().Carpeta),
    RequestPath = FotosService.RutaWeb,
    OnPrepareResponse = c =>
    {
        c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        c.Context.Response.Headers.XContentTypeOptions = "nosniff";
    }
});

app.UseRouting();
app.UseAuthentication();   // ¿quién es?
app.UseAuthorization();    // ¿puede entrar?

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();
app.MapWebhookMercadoPago();

app.Run();
