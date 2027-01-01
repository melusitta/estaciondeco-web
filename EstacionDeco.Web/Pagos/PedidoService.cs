using System.Globalization;
using EstacionDeco.Web.Carrito;
using EstacionDeco.Web.Data;
using EstacionDeco.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace EstacionDeco.Web.Pagos;

// Crea los pedidos y es el único lugar que cambia su estado.
public class PedidoService(TiendaContext db, MercadoPagoClient mercadoPago, ILogger<PedidoService> logger)
{
    // Guarda el pedido como Pendiente y pide a Mercado Pago el enlace para pagarlo.
    public async Task<Pedido> CrearAsync(
        DetalleCarrito carrito, string nombre, string email, string telefono,
        PuntoRetiro? retiro, PedidoEnvio? envio = null)
    {
        if (retiro is null == envio is null)
        {
            throw new ArgumentException("El pedido necesita un lugar de retiro o un envío, y no los dos.");
        }

        var pedido = new Pedido
        {
            Codigo = Guid.NewGuid().ToString("N"),
            CreadoUtc = DateTime.UtcNow,
            Nombre = nombre,
            Email = email,
            Telefono = telefono,
            RetiroNombre = retiro?.Nombre,
            RetiroDireccion = retiro?.Direccion,
            RetiroHorario = retiro?.Horario,
            Envio = envio,
            Total = carrito.Total + (envio?.Precio ?? 0m),
            Items = carrito.Lineas.Select(l => new PedidoItem
            {
                ProductoId = l.Producto.Id,
                Nombre = l.Producto.Nombre,
                PrecioUnitario = l.Producto.Precio,
                Cantidad = l.Cantidad
            }).ToList()
        };
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        try
        {
            var orden = await mercadoPago.CrearOrdenAsync(pedido);
            pedido.OrdenMercadoPagoId = orden.Id;
            pedido.CheckoutUrl = orden.CheckoutUrl;
        }
        catch (MercadoPagoException)
        {
            // El comprador nunca recibió un enlace, así que este pedido no se puede pagar.
            pedido.Estado = EstadoPedido.Cancelado;
            pedido.DetallePago = "sin_enlace_de_pago";
            await db.SaveChangesAsync();
            throw;
        }

        await db.SaveChangesAsync();
        return pedido;
    }

    // Pregunta a Mercado Pago cómo está la orden y actualiza el pedido.
    // Nunca confía en lo que dice la URL de retorno ni en el contenido del aviso.
    // Devuelve false si la orden no existe o no es de esta tienda.
    public async Task<bool> ActualizarAsync(string ordenId)
    {
        var orden = await mercadoPago.ObtenerOrdenAsync(ordenId);
        if (orden?.Id is null || orden.ExternalReference is null) return false;

        // En SQLite, esta transacción deja escribir a uno por vez. Si llegan dos avisos juntos,
        // el segundo espera, ve el pedido ya pagado y no descuenta el stock de nuevo.
        await using var transaccion = await db.Database.BeginTransactionAsync();

        var pedido = await db.Pedidos
            .Include(p => p.Items).ThenInclude(i => i.Producto)
            .FirstOrDefaultAsync(p => p.Codigo == orden.ExternalReference);
        if (pedido is null) return false;

        Aplicar(pedido, orden);

        await db.SaveChangesAsync();
        await transaccion.CommitAsync();
        return true;
    }

    private void Aplicar(Pedido pedido, OrdenMercadoPago orden)
    {
        if (pedido.OrdenMercadoPagoId is not null && pedido.OrdenMercadoPagoId != orden.Id)
        {
            Revisar(pedido, "Llegó una orden de Mercado Pago distinta de la original.");
            return;
        }

        pedido.OrdenMercadoPagoId = orden.Id;
        pedido.DetallePago = orden.StatusDetail;

        switch (orden.Status)
        {
            case "processed" when orden.StatusDetail is "accredited" or "partially_refunded":
                MarcarPagado(pedido, orden);
                if (orden.StatusDetail == "partially_refunded") Revisar(pedido, "Tiene un reembolso parcial.");
                break;

            case "refunded":
                pedido.Estado = EstadoPedido.Reembolsado;
                Revisar(pedido, "Se reembolsó: revisar si hay que reponer el stock.");
                break;

            case "charged_back":
                pedido.Estado = EstadoPedido.EnDisputa;
                Revisar(pedido, "El comprador desconoció el pago.");
                break;

            case "failed" when pedido.Estado == EstadoPedido.Pendiente:
                pedido.Estado = EstadoPedido.Rechazado;
                break;

            case "canceled" or "expired" when pedido.Estado is EstadoPedido.Pendiente or EstadoPedido.Rechazado:
                pedido.Estado = EstadoPedido.Cancelado;
                break;

            // "created", "processing" y "action_required" todavía no son un pago: no cambia nada.
        }
    }

    private void MarcarPagado(Pedido pedido, OrdenMercadoPago orden)
    {
        if (pedido.Estado == EstadoPedido.Pagado) return; // aviso repetido

        // El dinero tiene que coincidir con lo que calculó nuestro servidor.
        if (orden.Currency != "ARS"
            || Monto(orden.TotalAmount) != pedido.Total
            || !(Monto(orden.TotalPaidAmount) >= pedido.Total))
        {
            Revisar(pedido, "El monto o la moneda del pago no coincide con el pedido.");
            return;
        }

        pedido.Estado = EstadoPedido.Pagado;
        pedido.PagadoUtc = DateTime.UtcNow;

        foreach (var item in pedido.Items)
        {
            if (item.Producto.Stock < item.Cantidad)
            {
                Revisar(pedido, $"Falta stock de \"{item.Nombre}\".");
            }
            item.Producto.Stock = Math.Max(0, item.Producto.Stock - item.Cantidad);
        }
    }

    private void Revisar(Pedido pedido, string motivo)
    {
        if (pedido.Revision?.Contains(motivo) == true) return;

        logger.LogWarning("Revisar el pedido {Id}: {Motivo}", pedido.Id, motivo);
        var texto = $"{pedido.Revision} {motivo}".Trim();
        pedido.Revision = texto.Length > 500 ? texto[..500] : texto;
        pedido.RevisionResuelta = false; // hay un motivo nuevo
    }

    private static decimal? Monto(string? texto) =>
        decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var monto) ? monto : null;
}
