using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class MenuPrincipalVR : MonoBehaviour
{
    [Header("Paneles del Menú")]
    public GameObject panelRegistro;
    public GameObject panelPrincipal;
    public GameObject panelEstadisticas;
    public GameObject panelCreditos;

    [Header("Usuario en Panel Principal")]
    public TMP_Text txtNombreUsuario; // Arrastra aquí el texto donde saldrá el nombre

    [Header("Selección de Nombre")]
    public Color colorNormal = Color.white;
    public Color colorSeleccionado = Color.green;

    [Header("Configuración VR y Escena")]
    public Camera camaraVR;
    public string nombreEscenaJuego = "PruebaEscenarioVideosRandom";

    private const string CLAVE_NOMBRE = "NombreUsuarioVR";
    private string nombreTemporal = "";
    private Image botonSeleccionadoActual = null;

    void Start()
    {
        if (camaraVR == null) camaraVR = Camera.main;

        if (PlayerPrefs.HasKey(CLAVE_NOMBRE))
        {
            ActualizarNombreEnPantalla(PlayerPrefs.GetString(CLAVE_NOMBRE));
            MostrarPanelPrincipal();
        }
        else
        {
            MostrarRegistro();
        }
    }

    // Conecta esta función también a tu botón "Cambiar nombre"
    public void MostrarRegistro()
    {
        if (camaraVR != null)
        {
            camaraVR.clearFlags = CameraClearFlags.SolidColor;
            camaraVR.backgroundColor = Color.black;
        }

        // Limpia cualquier selección previa
        nombreTemporal = "";
        if (botonSeleccionadoActual != null)
        {
            botonSeleccionadoActual.color = colorNormal;
            botonSeleccionadoActual = null;
        }

        if (panelRegistro != null) panelRegistro.SetActive(true);
        if (panelPrincipal != null) panelPrincipal.SetActive(false);
        if (panelEstadisticas != null) panelEstadisticas.SetActive(false);
        if (panelCreditos != null) panelCreditos.SetActive(false);
    }

    // Conecta esta función a cada botón de nombre
    public void MarcarNombre(Button botonPresionado)
    {
        if (botonSeleccionadoActual != null)
            botonSeleccionadoActual.color = colorNormal;

        botonSeleccionadoActual = botonPresionado.GetComponent<Image>();
        if (botonSeleccionadoActual != null)
            botonSeleccionadoActual.color = colorSeleccionado;

        TMP_Text textoDelBoton = botonPresionado.GetComponentInChildren<TMP_Text>();
        if (textoDelBoton != null)
            nombreTemporal = textoDelBoton.text;
    }

    // Conecta esta función al botón "Aceptar"
    public void ConfirmarNombre()
    {
        if (string.IsNullOrEmpty(nombreTemporal)) return;

        PlayerPrefs.SetString(CLAVE_NOMBRE, nombreTemporal);
        PlayerPrefs.Save();

        ActualizarNombreEnPantalla(nombreTemporal);
        MostrarPanelPrincipal();
    }

    private void ActualizarNombreEnPantalla(string nombre)
    {
        if (txtNombreUsuario != null)
            txtNombreUsuario.text = nombre;
    }

    public void MostrarPanelPrincipal()
    {
        if (camaraVR != null)
            camaraVR.clearFlags = CameraClearFlags.Skybox;

        if (panelRegistro != null) panelRegistro.SetActive(false);
        if (panelPrincipal != null) panelPrincipal.SetActive(true);
        if (panelEstadisticas != null) panelEstadisticas.SetActive(false);
        if (panelCreditos != null) panelCreditos.SetActive(false);
    }

    public void MostrarEstadisticas()
    {
        if (panelPrincipal != null) panelPrincipal.SetActive(false);
        if (panelEstadisticas != null) panelEstadisticas.SetActive(true);
        if (panelCreditos != null) panelCreditos.SetActive(false);
    }

    public void MostrarCreditos()
    {
        if (panelPrincipal != null) panelPrincipal.SetActive(false);
        if (panelEstadisticas != null) panelEstadisticas.SetActive(false);
        if (panelCreditos != null) panelCreditos.SetActive(true);
    }

    public void Jugar()
    {
        SceneManager.LoadScene(nombreEscenaJuego);
    }

    public void SalirDelJuego()
    {
        Application.Quit();
    }
}