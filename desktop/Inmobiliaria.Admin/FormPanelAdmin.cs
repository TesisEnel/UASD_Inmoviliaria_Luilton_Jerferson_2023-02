using System.Net;
using System.Net.Http.Json;
using Inmobiliaria.Contracts;

namespace Inmobiliaria.Admin;

public partial class FormPanelAdmin : Form
{
    private static readonly Color Verde = Color.FromArgb(35, 74, 59);
    private readonly HttpClient? api;
    private readonly CancellationTokenSource fin = new();
    private bool ocupado;
    private bool reportesCargados;
    private string tituloPanel = "";
    private sealed record VendedorPendiente(int IdVendedor, string Nombre, string Correo, DateTime FechaSolicitud);

    public FormPanelAdmin()
    {
        InitializeComponent();
        Text = "Inmobiliaria · Panel administrativo";
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(248, 249, 244);
    }

    internal FormPanelAdmin(HttpClient api, string administrador) : this()
    {
        this.api = api;
        Text += $" · {administrador}";
        tituloPanel = Text;
        FormClosed += (_, _) => { fin.Cancel(); fin.Dispose(); };
        Shown += async (_, _) => await ConectarControles();
    }

    private T? Buscar<T>(string nombre) where T : Control =>
        Controls.Find(nombre, true).OfType<T>().FirstOrDefault();

    private async Task ConectarControles()
    {
        ConfigurarTabla(dataGridView1);
        ConfigurarTabla(dataGridView2);
        button5.Click += (_, _) => Close();

        button1.Click += async (_, _) => await Ejecutar(() => CargarVendedores(dataGridView1));
        button2.Click += async (_, _) => await Ejecutar(() => Decidir(dataGridView1, textBox1, true));
        button3.Click += async (_, _) => await Ejecutar(() => Decidir(dataGridView1, textBox1, false));
        button4.Click += async (_, _) => await Ejecutar(() => CargarReportes(dataGridView2));
        tabControl1.SelectedIndexChanged += async (_, _) =>
        {
            if (tabControl1.SelectedTab == tabPage2 && !reportesCargados)
                await Ejecutar(() => CargarReportes(dataGridView2));
        };
        await Ejecutar(() => CargarVendedores(dataGridView1));
    }

    private static void ConfigurarTabla(DataGridView tabla)
    {
        tabla.ReadOnly = true;
        tabla.AllowUserToAddRows = false;
        tabla.AllowUserToDeleteRows = false;
        tabla.MultiSelect = false;
        tabla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        tabla.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        tabla.BackgroundColor = Color.White;
        tabla.DefaultCellStyle.SelectionBackColor = Color.FromArgb(213, 229, 207);
        tabla.DefaultCellStyle.SelectionForeColor = Verde;
    }

    private void Estado(string texto)
    {
        if (Buscar<StatusStrip>("barraEstado")?.Items["lblEstadoPanel"] is ToolStripStatusLabel etiqueta)
            etiqueta.Text = texto;
        else if (!IsDisposed)
            Text = $"{tituloPanel} — {texto}";
    }

    private async Task Ejecutar(Func<Task> accion)
    {
        if (ocupado) return;
        ocupado = true;
        tabControl1.Enabled = false;
        UseWaitCursor = true;
        try { await accion(); }
        catch (OperationCanceledException) when (IsDisposed || Disposing) { }
        catch (OperationCanceledException) { MostrarError("La operación tardó demasiado. Actualiza antes de reintentar."); }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            MostrarError("La sesión expiró. Vuelve a iniciar sesión.");
            Close();
        }
        catch (HttpRequestException ex) { MostrarError(ex.Message); }
        catch (System.Text.Json.JsonException) { MostrarError("La API devolvió una respuesta inesperada."); }
        finally
        {
            ocupado = false;
            if (!IsDisposed)
            {
                tabControl1.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    private void MostrarError(string mensaje)
    {
        if (IsDisposed || Disposing) return;
        Estado(mensaje);
        MessageBox.Show(this, mensaje, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task CargarVendedores(DataGridView tabla)
    {
        var vendedores = await api!.GetFromJsonAsync<List<VendedorPendiente>>(
            "api/v1/admin/vendedores/pendientes", fin.Token) ?? [];
        if (IsDisposed) return;
        tabla.DataSource = vendedores;
        if (tabla.Columns["IdVendedor"] is { } id) id.HeaderText = "ID";
        if (tabla.Columns["FechaSolicitud"] is { } fecha) fecha.HeaderText = "Fecha de solicitud";
        Estado($"{tabla.Rows.Count} vendedores pendientes.");
    }

    private async Task CargarReportes(DataGridView tabla)
    {
        var reportes = await api!.GetFromJsonAsync<List<ReporteAdminDto>>(
            "api/v1/admin/reportes", fin.Token) ?? [];
        if (IsDisposed) return;
        tabla.DataSource = reportes;
        reportesCargados = true;
        if (tabla.Columns["IdReporte"] is { } id) id.HeaderText = "ID";
        if (tabla.Columns["Categoria"] is { } categoria) categoria.HeaderText = "Categoría";
        if (tabla.Columns["Descripcion"] is { } descripcion) descripcion.HeaderText = "Descripción";
        Estado($"{tabla.Rows.Count} reportes.");
    }

    private async Task Decidir(DataGridView tabla, TextBox motivo, bool aceptar)
    {
        if (tabla.CurrentRow?.DataBoundItem is not VendedorPendiente vendedor)
        {
            MostrarError("Selecciona un vendedor pendiente.");
            return;
        }

        var razon = motivo.Text.Trim();
        if (!aceptar && razon.Length == 0)
        {
            MostrarError("Escribe el motivo del rechazo.");
            motivo.Focus();
            return;
        }

        var accion = aceptar ? "aprobar" : "rechazar";
        if (MessageBox.Show(this, $"¿Quieres {accion} a {vendedor.Nombre}?", "Confirmar decisión",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        using var respuesta = await api!.PostAsJsonAsync($"api/v1/admin/vendedores/{vendedor.IdVendedor}/{accion}",
            new DecisionRequest(aceptar ? null : razon), fin.Token);
        if (IsDisposed) return;
        if (respuesta.StatusCode == HttpStatusCode.Conflict)
        {
            await CargarVendedores(tabla);
            MostrarError("El vendedor ya no está pendiente. La lista fue actualizada.");
            return;
        }
        respuesta.EnsureSuccessStatusCode();
        motivo.Clear();
        await CargarVendedores(tabla);
        Estado(aceptar ? "Vendedor aprobado." : "Vendedor rechazado.");
    }

}
