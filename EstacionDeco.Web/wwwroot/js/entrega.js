// Al tocar una forma de entrega, muestra su precio y el total sin recargar la página.
// Los importes ya vienen calculados por el servidor. Sin JavaScript la compra funciona igual:
// el total se ve en el paso siguiente.
const formulario = document.getElementById("opciones-entrega");

function mostrar() {
  const elegida = formulario.querySelector("input[name=entrega]:checked");
  if (!elegida) return;
  document.getElementById("precio-envio").textContent = elegida.dataset.envio;
  document.getElementById("total").textContent = elegida.dataset.total;
}

if (formulario) {
  formulario.addEventListener("change", () => {
    mostrar();
    // Recuerda la elección. Si falla no importa: se guarda igual al continuar.
    fetch("/carrito?handler=Elegir", { method: "POST", body: new FormData(formulario) }).catch(() => {});
  });

  // Al volver con el botón "atrás", el navegador puede restaurar otra opción.
  window.addEventListener("pageshow", mostrar);
}
