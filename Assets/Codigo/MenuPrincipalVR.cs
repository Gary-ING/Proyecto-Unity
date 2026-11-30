using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Firebase;
using Firebase.Extensions;
using Firebase.Firestore;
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

    [Header("Tablas de Estadísticas (TextMeshPro)")]
    public TMP_Text txtEstadisticasEstadios;          // Texto 1: Estadios con más aciertos
    public TMP_Text txtEstadisticasPodioUsuarios;     // Texto 2: Podio de usuarios (1ro al último)
    public TMP_Text txtEstadisticasHistorialEquipos;  // Texto 3: Historial de equipos

    [Header("Selección de Nombre")]
    public Color colorNormal = Color.white;
    public Color colorSeleccionado = Color.green;

    [Header("Configuración VR y Escena")]
    public Camera camaraVR;
    public string nombreEscenaJuego = "PruebaEscenarioVideosRandom";
    public string[] nombresEquipos = { "Alemania", "Brasil", "Inglaterra", "Japón", "México" };

    private const string CLAVE_NOMBRE = "NombreUsuarioVR";
    private const string PREF_USUARIO_ID = "VR_UsuarioID_Local";
    private const string PREF_USUARIO_NOMBRE = "VR_UsuarioNombre_Local";
    private const string PREF_SALDO_RESPALDO = "VR_Saldo_Respaldo";

    private string nombreTemporal = "";
    private Image botonSeleccionadoActual = null;

    private FirebaseFirestore db;
    private bool firestoreListo = false;
    private string usuarioIdLocal = "";
    private string nombreUsuarioActual = "";

    void Start()
    {
        if (camaraVR == null) camaraVR = Camera.main;

        InicializarIdentidadYFirestore();

        if (PlayerPrefs.HasKey(CLAVE_NOMBRE))
        {
            string guardado = PlayerPrefs.GetString(CLAVE_NOMBRE);
            nombreUsuarioActual = guardado;
            PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, guardado);
            PlayerPrefs.Save();

            ActualizarNombreEnPantalla(guardado);
            MostrarPanelPrincipal();
        }
        else
        {
            MostrarRegistro();
        }
    }

    private void InicializarIdentidadYFirestore()
    {
        usuarioIdLocal = PlayerPrefs.GetString(PREF_USUARIO_ID, "");
        if (string.IsNullOrEmpty(usuarioIdLocal))
        {
            string baseId = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(baseId) || baseId == SystemInfo.unsupportedIdentifier || baseId.Length < 6)
            {
                baseId = Guid.NewGuid().ToString("N").Substring(0, 10);
            }
            else
            {
                baseId = baseId.Substring(0, Math.Min(12, baseId.Length));
            }

            usuarioIdLocal = "user_" + baseId;
            PlayerPrefs.SetString(PREF_USUARIO_ID, usuarioIdLocal);
            PlayerPrefs.Save();
        }

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                try
                {
                    db = FirebaseFirestore.DefaultInstance;
                    firestoreListo = true;

                    if (!string.IsNullOrEmpty(nombreUsuarioActual))
                    {
                        SincronizarUsuarioEnFirestore(nombreUsuarioActual);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("Error al inicializar Firestore en menú: " + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("Dependencias de Firebase no disponibles en menú: " + task.Result);
            }
        });
    }

    private void SincronizarUsuarioEnFirestore(string nombre)
    {
        if (!firestoreListo || db == null || string.IsNullOrEmpty(usuarioIdLocal) || string.IsNullOrWhiteSpace(nombre))
            return;

        DocumentReference docRef = db.Collection("usuarios").Document(usuarioIdLocal);

        docRef.GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled) return;

            int saldoAUsar = PlayerPrefs.HasKey(PREF_SALDO_RESPALDO)
                ? PlayerPrefs.GetInt(PREF_SALDO_RESPALDO, 5000)
                : 5000;

            if (task.Result.Exists)
            {
                var datos = task.Result.ToDictionary();
                if (datos != null)
                {
                    if (datos.ContainsKey("saldo"))
                        saldoAUsar = Convert.ToInt32(datos["saldo"]);
                    else if (datos.ContainsKey("Fichas"))
                        saldoAUsar = Convert.ToInt32(datos["Fichas"]);
                }
            }
            else
            {
                saldoAUsar = 5000;
            }

            PlayerPrefs.SetInt(PREF_SALDO_RESPALDO, saldoAUsar);
            PlayerPrefs.Save();

            Dictionary<string, object> dataUsuario = new Dictionary<string, object>
            {
                { "userId", usuarioIdLocal },
                { "username", nombre },
                { "saldo", saldoAUsar },
                { "ultimaActualizacion", FieldValue.ServerTimestamp }
            };

            docRef.SetAsync(dataUsuario, SetOptions.MergeAll);
        });
    }

    // Conecta esta función también a tu botón "Cambiar nombre"
    public void MostrarRegistro()
    {
        if (camaraVR != null)
        {
            camaraVR.clearFlags = CameraClearFlags.SolidColor;
            camaraVR.backgroundColor = Color.black;
        }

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

        nombreUsuarioActual = nombreTemporal;
        PlayerPrefs.SetString(CLAVE_NOMBRE, nombreTemporal);
        PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, nombreTemporal);
        PlayerPrefs.Save();

        ActualizarNombreEnPantalla(nombreTemporal);
        SincronizarUsuarioEnFirestore(nombreTemporal);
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

        if (txtEstadisticasEstadios != null)
            txtEstadisticasEstadios.text = "Estadios con más aciertos\nCargando...";

        if (txtEstadisticasPodioUsuarios != null)
            txtEstadisticasPodioUsuarios.text = "Podio de usuarios\nCargando...";

        if (txtEstadisticasHistorialEquipos != null)
            txtEstadisticasHistorialEquipos.text = "Historial de equipos\nCargando...";

        CargarEstadisticasEstadios();
        CargarEstadisticasPodioUsuarios();
        CargarEstadisticasHistorialEquipos();
    }

    private void CargarEstadisticasEstadios()
    {
        if (txtEstadisticasEstadios == null) return;

        if (!firestoreListo || db == null)
        {
            txtEstadisticasEstadios.text = "Estadios con más aciertos\nSin conexión a Firestore";
            return;
        }

        db.Collection("Estadios").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null)
            {
                txtEstadisticasEstadios.text = "Estadios con más aciertos\nNo se pudieron cargar los datos";
                return;
            }

            List<(string estadio, int aciertos)> ranking = new List<(string, int)>();

            foreach (DocumentSnapshot doc in task.Result.Documents)
            {
                var d = doc.ToDictionary();
                if (d == null) continue;

                string nombre = doc.Id;
                if (d.ContainsKey("nombreEstadio") && !string.IsNullOrWhiteSpace(d["nombreEstadio"]?.ToString()))
                    nombre = d["nombreEstadio"].ToString();
                else if (d.ContainsKey("Pais / Estadio") && !string.IsNullOrWhiteSpace(d["Pais / Estadio"]?.ToString()))
                    nombre = d["Pais / Estadio"].ToString();

                int aciertos = 0;
                if (d.ContainsKey("ApuestasAcertadas"))
                    aciertos = Convert.ToInt32(d["ApuestasAcertadas"]);
                else if (d.ContainsKey("apuestasAcertadas"))
                    aciertos = Convert.ToInt32(d["apuestasAcertadas"]);

                ranking.Add((nombre, aciertos));
            }

            ranking.Sort((a, b) => b.aciertos.CompareTo(a.aciertos));

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Estadios con más aciertos");
            sb.AppendLine("Estadio | Aciertos");

            for (int i = 0; i < ranking.Count; i++)
            {
                sb.AppendLine($"{i + 1}. {ranking[i].estadio} — {ranking[i].aciertos}");
            }

            txtEstadisticasEstadios.text = sb.ToString();
        });
    }

    private void CargarEstadisticasPodioUsuarios()
    {
        if (txtEstadisticasPodioUsuarios == null) return;

        if (!firestoreListo || db == null)
        {
            txtEstadisticasPodioUsuarios.text = "Podio de usuarios\nSin conexión a Firestore";
            return;
        }

        db.Collection("usuarios").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null)
            {
                txtEstadisticasPodioUsuarios.text = "Podio de usuarios\nNo se pudo cargar el ranking";
                return;
            }

            List<(string nombre, int dinero)> rankingUsuarios = new List<(string, int)>();

            foreach (DocumentSnapshot doc in task.Result.Documents)
            {
                var d = doc.ToDictionary();
                if (d == null) continue;

                string nombre = doc.Id;
                if (d.ContainsKey("username") && !string.IsNullOrWhiteSpace(d["username"]?.ToString()))
                    nombre = d["username"].ToString();
                else if (d.ContainsKey("Nombre") && !string.IsNullOrWhiteSpace(d["Nombre"]?.ToString()))
                    nombre = d["Nombre"].ToString();

                int dinero = 0;
                if (d.ContainsKey("saldo"))
                    dinero = Convert.ToInt32(d["saldo"]);
                else if (d.ContainsKey("Fichas"))
                    dinero = Convert.ToInt32(d["Fichas"]);

                rankingUsuarios.Add((nombre, dinero));
            }

            rankingUsuarios.Sort((a, b) => b.dinero.CompareTo(a.dinero));

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Podio de usuarios");
            sb.AppendLine("Puesto | Usuario | Saldo");

            for (int i = 0; i < rankingUsuarios.Count; i++)
            {
                sb.AppendLine($"{i + 1}. {rankingUsuarios[i].nombre} — {rankingUsuarios[i].dinero}");
            }

            txtEstadisticasPodioUsuarios.text = sb.ToString();
        });
    }

    private void CargarEstadisticasHistorialEquipos()
    {
        if (txtEstadisticasHistorialEquipos == null) return;

        if (!firestoreListo || db == null)
        {
            txtEstadisticasHistorialEquipos.text = "Historial de equipos\nSin conexión a Firestore";
            return;
        }

        db.Collection("Equipos").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null)
            {
                txtEstadisticasHistorialEquipos.text = "Historial de equipos\nNo se pudieron cargar los equipos";
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Historial de equipos");

            foreach (DocumentSnapshot doc in task.Result.Documents)
            {
                var d = doc.ToDictionary();
                if (d == null) continue;

                string equipo = doc.Id;
                if (d.ContainsKey("nombreEquipo") && !string.IsNullOrWhiteSpace(d["nombreEquipo"]?.ToString()))
                    equipo = d["nombreEquipo"].ToString();

                sb.AppendLine($"\n[{equipo}]");

                if (d.ContainsKey("historial") && d["historial"] is IEnumerable<object> rawItems)
                {
                    List<string> items = new List<string>();
                    foreach (object item in rawItems)
                    {
                        if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                            items.Add(item.ToString());
                    }

                    int inicio = Math.Max(0, items.Count - 4);
                    for (int i = items.Count - 1; i >= inicio; i--)
                    {
                        sb.AppendLine($"• {items[i]}");
                    }
                }
            }

            txtEstadisticasHistorialEquipos.text = sb.ToString();
        });
    }

    public void MostrarCreditos()
    {
        if (panelPrincipal != null) panelPrincipal.SetActive(false);
        if (panelEstadisticas != null) panelEstadisticas.SetActive(false);
        if (panelCreditos != null) panelCreditos.SetActive(true);
    }

    public void Jugar()
    {
        if (!string.IsNullOrEmpty(nombreUsuarioActual))
        {
            PlayerPrefs.SetString(CLAVE_NOMBRE, nombreUsuarioActual);
            PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, nombreUsuarioActual);
            PlayerPrefs.Save();
        }

        SceneManager.LoadScene(nombreEscenaJuego);
    }

    public void SalirDelJuego()
    {
        Application.Quit();
    }
}