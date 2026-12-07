using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Inmobiliaria.Contracts;

namespace Inmobiliaria.Admin;

public partial class Formlogin : Form
{
    private const string ApiUrl = "http://localhost:5180/";
    private readonly HttpClient api = new()
    {
        BaseAddress = new Uri(ApiUrl),
        Timeout = TimeSpan.FromSeconds(15)
    };
    private bool ingresando;

    public Formlogin()
    {
        InitializeComponent();
        AcceptButton = button1;
        FormClosed += (_, _) => api.Dispose();
    }

    private async void button1_Click(object sender, EventArgs e)
    {
        if (ingresando) return;

        var correo = textBox1.Text.Trim();
        if (correo.Length == 0 || textBox2.Text.Length == 0)
        {
            MostrarAviso("Introduce el correo y la contraseña.");
            (correo.Length == 0 ? textBox1 : textBox2).Focus();
            return;
        }

        var credenciales = new LoginRequest(correo, textBox2.Text);
        textBox2.Clear();
        ingresando = true;
        button1.Enabled = textBox1.Enabled = textBox2.Enabled = false;
        button1.Text = "Entrando…";
        try
        {
            using var respuesta = await api.PostAsJsonAsync("api/v1/auth/login", credenciales);
            Validar(respuesta);
            var sesion = await respuesta.Content.ReadFromJsonAsync<LoginResponse>();
            if (sesion?.Usuario.Rol != "Administrador")
                throw new InvalidOperationException("Se requiere una cuenta de administrador.");

            api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion.AccessToken);
            using var acceso = await api.GetAsync("api/v1/admin/vendedores/pendientes");
            Validar(acceso);
            if (IsDisposed) return;

            using var panel = new FormPanelAdmin(api, sesion.Usuario.Nombre);
            Hide();
            try { await panel.ShowDialogAsync(); }
            finally
            {
                // Reutiliza el login; no esperes otra tarea hasta que esa ventana se cierre.
                if (!IsDisposed) Visible = true;
            }
        }
        catch (InvalidOperationException ex) { MostrarAviso(ex.Message); }
        catch (HttpRequestException) { MostrarAviso("No se pudo conectar con la API. Comprueba que esté iniciada."); }
        catch (TaskCanceledException) { MostrarAviso("La API tardó demasiado. Intenta de nuevo."); }
        catch (JsonException) { MostrarAviso("La API devolvió una respuesta inesperada."); }
        finally
        {
            api.DefaultRequestHeaders.Authorization = null;
            ingresando = false;
            if (!IsDisposed)
            {
                button1.Enabled = textBox1.Enabled = textBox2.Enabled = true;
                button1.Text = "Iniciar sesión";
                textBox2.Focus();
            }
        }
    }

    private static void Validar(HttpResponseMessage respuesta)
    {
        if (!respuesta.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(respuesta.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Correo o contraseña incorrectos, o sesión expirada.",
                HttpStatusCode.Forbidden => "La cuenta no tiene permisos administrativos suficientes.",
                _ => $"La API respondió con el código {(int)respuesta.StatusCode}."
            });
        }
    }

    private void MostrarAviso(string texto)
    {
        if (!IsDisposed) MessageBox.Show(this, texto, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
