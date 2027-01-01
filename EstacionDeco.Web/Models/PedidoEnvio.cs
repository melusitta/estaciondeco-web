using System.ComponentModel.DataAnnotations;

namespace EstacionDeco.Web.Models;

public enum TipoEntrega
{
    Retiro,      // en persona, en la estación o la plaza
    Domicilio,   // el correo lo lleva a la casa
    Sucursal     // se retira en una sucursal del correo
}

// Los datos del envío por correo de un pedido. Los pedidos que se retiran en persona no lo tienen.
// Es una copia del momento de la compra: no cambia aunque después cambien los precios o las medidas.
public class PedidoEnvio
{
    // Es a la vez la clave de esta tabla y el pedido al que pertenece: uno por pedido.
    [Key]
    public int PedidoId { get; set; }

    public TipoEntrega Tipo { get; set; }

    [MaxLength(80)]
    public required string Servicio { get; set; }

    // Lo que pagó el comprador. Es 0 si tuvo envío gratis.
    public decimal Precio { get; set; }

    // Lo que cotizó el correo. Si hubo envío gratis, es lo que paga la tienda.
    public decimal Costo { get; set; }

    // true = el precio lo inventó el cotizador de prueba.
    public bool EsDePrueba { get; set; }

    [MaxLength(100)]
    public required string Estimado { get; set; }

    [MaxLength(4)]
    public required string CodigoPostal { get; set; }

    // ---------- Solo a domicilio ----------
    [MaxLength(100)]
    public string? Calle { get; set; }

    [MaxLength(10)]
    public string? Numero { get; set; }

    [MaxLength(3)]
    public string? Piso { get; set; }

    [MaxLength(3)]
    public string? Departamento { get; set; }

    [MaxLength(80)]
    public string? Localidad { get; set; }

    // La letra que usa el correo, por ejemplo "B". El nombre está en Provincias.
    [MaxLength(1)]
    public string? Provincia { get; set; }

    // ---------- Solo a sucursal ----------
    [MaxLength(20)]
    public string? SucursalCodigo { get; set; }

    [MaxLength(100)]
    public string? SucursalNombre { get; set; }

    [MaxLength(200)]
    public string? SucursalDireccion { get; set; }

    // ---------- El paquete ----------
    public int PesoGramos { get; set; }
    public int LargoCm { get; set; }
    public int AnchoCm { get; set; }
    public int AltoCm { get; set; }
}

// Una sola fila, que se edita desde el panel.
public class AjustesEnvio
{
    public int Id { get; set; }

    // Desde qué monto de productos el envío clásico es gratis. null = nunca.
    public decimal? GratisDesde { get; set; }
}
