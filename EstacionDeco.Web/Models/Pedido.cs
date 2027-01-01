using System.ComponentModel.DataAnnotations;

namespace EstacionDeco.Web.Models;

public enum EstadoPedido
{
    Pendiente,     // todavía no hay un pago confirmado
    Pagado,        // Mercado Pago confirmó que el dinero se acreditó
    Rechazado,     // el pago falló
    Cancelado,     // se canceló o venció sin pago
    Reembolsado,   // se devolvió todo el dinero
    EnDisputa      // el comprador desconoció el pago (contracargo)
}

public class Pedido
{
    public int Id { get; set; }

    // Identificador público, imposible de adivinar. Va en la URL y en Mercado Pago.
    [MaxLength(64)]
    public required string Codigo { get; set; }

    public DateTime CreadoUtc { get; set; }
    public DateTime? PagadoUtc { get; set; }

    [MaxLength(100)]
    public required string Nombre { get; set; }

    [MaxLength(128)]
    public required string Email { get; set; }

    [MaxLength(30)]
    public required string Telefono { get; set; }

    public decimal Total { get; set; }
    public EstadoPedido Estado { get; set; }

    [MaxLength(64)]
    public string? OrdenMercadoPagoId { get; set; }

    [MaxLength(1000)]
    public string? CheckoutUrl { get; set; }

    // Último detalle que informó Mercado Pago, por ejemplo "accredited".
    [MaxLength(100)]
    public string? DetallePago { get; set; }

    // Algo que una persona tiene que mirar, como un pago sin stock suficiente.
    [MaxLength(500)]
    public string? Revision { get; set; }

    // La persona a cargo ya se ocupó de lo que dice Revision.
    public bool RevisionResuelta { get; set; }

    // Copia del lugar elegido: si después cambia en el panel, este pedido no se modifica.
    // Los pedidos anteriores a los retiros no lo tienen.
    [MaxLength(80)]
    public string? RetiroNombre { get; set; }

    [MaxLength(200)]
    public string? RetiroDireccion { get; set; }

    [MaxLength(200)]
    public string? RetiroHorario { get; set; }

    // Solo si va por correo.
    public PedidoEnvio? Envio { get; set; }

    // Está preparado y esperando que lo retiren. Si va por correo, ya se despachó.
    public DateTime? ListoUtc { get; set; }

    public DateTime? EntregadoUtc { get; set; }

    // Solo se ve en el panel.
    [MaxLength(1000)]
    public string? NotaInterna { get; set; }

    public List<PedidoItem> Items { get; set; } = [];
}

// Copia el nombre y el precio del momento de la compra:
// si después cambian en el catálogo, el pedido no se modifica.
public class PedidoItem
{
    public int Id { get; set; }
    public int PedidoId { get; set; }

    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;

    [MaxLength(120)]
    public required string Nombre { get; set; }

    public decimal PrecioUnitario { get; set; }
    public int Cantidad { get; set; }

    public decimal Subtotal => PrecioUnitario * Cantidad;
}
