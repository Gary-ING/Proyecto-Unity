using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using Firebase;
using Firebase.Extensions;
using Firebase.Firestore;
using TMPro;
using UnityEngine.Networking;

[System.Serializable]
public class EstadioData
{
    public string nombreEstadio;
    [Tooltip("1 - AzulGol, 2 - BlancoGol, 3 - AzulPara, 4 - BlancoPara")]
    public VideoClip[] videos = new VideoClip[4];
}

[System.Serializable]
public class PartidoHistorialItem
{
    public string rival;
    public string resultado;
}

[System.Serializable]
public class EquipoHistorialData
{
    public string nombreEquipo;
    public List<PartidoHistorialItem> ultimosCinco = new List<PartidoHistorialItem>();
}

[System.Serializable]
public class HistorialEquiposWebResponse
{
    public List<EquipoHistorialData> equipos = new List<EquipoHistorialData>();
}

[System.Serializable]
public class GeminiPart { public string text; }

[System.Serializable]
public class GeminiContent { public GeminiPart[] parts; }

[System.Serializable]
public class GeminiRequest { public GeminiContent[] contents; }

[System.Serializable]
public class GeminiCandidate { public GeminiContent content; }

[System.Serializable]
public class GeminiResponse { public GeminiCandidate[] candidates; }

public class ControladorPartidoVR : MonoBehaviour
{
    private struct EscenarioAleatorioResultado
    {
        public int indiceEstadio;
        public int indiceAzul;
        public int indiceBlanco;
        public List<int> secuenciaVideos;
    }

    [Header("1. Estadios y Equipos")]
    public EstadioData[] estadios; // Pon tamaño 5 en el Inspector
    public string[] nombresEquipos = { "Alemania", "Brasil", "Inglaterra", "Japón", "México" };

    [Header("2. Video y Audio")]
    public VideoPlayer videoPlayer;
    public AudioSource audioSource;        // El que ya tienes (para silbato e inicio)
    public AudioSource musicaFondo;        // El segundo Audio Source (para la música)
    public AudioClip sonidoInicioPartido;
    public AudioClip sonidoSilbatoFinal;

    [Header("3. Paneles de UI (World Space Canvas)")]
    public GameObject panelApuestas;
    public GameObject panelMarcador;
    public GameObject panelFinPartido;
    public RectTransform panelResultadoAnimado; // El que baja desde arriba
    public GameObject[] podios; // Arrastra aquí los 3 podios en orden (3ro, 2do, 1ro)

    [Header("4. Textos (TextMeshPro)")]
    public TextMeshProUGUI txtEnfrentamiento;            // Ej: "México (Azul) vs Alemania (Blanco)"
    public TextMeshProUGUI txtEstadio;                   // Ej: "Estadio: Inglaterra"
    public TextMeshProUGUI txtMarcador;                  // Ej: "0 - 0"
    public TextMeshProUGUI txtResultadoApuesta;          // "¡Sí acertaste!" / "No acertaste"
    public TextMeshProUGUI txtDetalleSaldoResultado;     // Ej: "Has ganado 1000. Saldo actual: 6000" o "Perdiste. Saldo actual: 4500"
    public TextMeshProUGUI txtEstadiosMasAciertos;        // Muestra "Estadios con más aciertos" y la tabla de los 5 estadios
    public TextMeshProUGUI txtPodioUsuarios;             // Podio de usuarios ordenado de mayor a menor saldo
    public TextMeshProUGUI txtHistorialEquipoIzquierdo;  // Lado izquierdo (Equipo Azul) en panelApuestas
    public TextMeshProUGUI txtHistorialEquipoDerecho;    // Lado derecho (Equipo Blanco) en panelApuestas

    [Header("Botones de Apuesta")]
    public BotonMiradaVR btnAzul;
    public BotonMiradaVR btnEmpate;
    public BotonMiradaVR btnBlanco;
    public BotonMiradaVR btnIniciar;

    [Header("5. Configuración del Partido")]
    public string nombreEscenaMenu = "MenuInicial";
    public int totalVideosPorPartido = 6;
    public float duracionBajadaResultado = 1.5f; // Más tiempo para que baje suave
    public float distanciaInicioBajada = 300f;   // Qué tan arriba empieza
    public float pausaAntesDePodios = 0.5f;      // Espera tras llegar a su lugar

    [Header("6. Firebase Firestore e Historial")]
    public TextMeshProUGUI txtHistorialApuestas; // Muestra el historial de apuestas del usuario
    public bool usarFirestoreEnAndroid = true;

    [Header("7. Asistente NPC (Gemini API)")]
    [Tooltip("Pega aquí tu API Key de Google AI Studio / Gemini")]
    public string geminiApiKey = "";
    public string modeloGemini = "gemini-3.5-flash-lite";
    public TextMeshProUGUI txtConsejoNPC; // Texto del NPC / ayuda para elegir
    public int maxPartidosHistorialNPC = 5;

    [Header("8. Historial Web (Compañero)")]
    public string urlHistorialEquiposWeb = ""; // Pega aquí la URL del JSON de tu compañero
    private const string PREF_HISTORIAL_WEB_CACHE = "VR_HistorialEquiposWeb_Cache";

    private bool consultandoGemini = false;

    [Header("Mirada Continua para Apuesta")]
    public RayoMiradaVR rayoMirada;
    public BotonMiradaVR btnAumentarApuesta;
    public BotonMiradaVR btnDisminuirApuesta;
    public float intervaloAjusteMirada = 0.2f;

    [Header("Apuestas y Saldo")]
    public TextMeshProUGUI txtSaldoDisponible; // Ej: "Saldo disponible: 5000"
    public TextMeshProUGUI txtMontoApuesta;    // El texto en medio entre '-' y '+'
    public int pasoApuesta = 100;
    public int apuestaMinima = 100;

    private int saldo = 5000;
    private int apuestaActual = 100;
    private float proximoAjuste = 0f;

    private FirebaseFirestore db;
    private bool firestoreListo = false;
    private string usuarioIdLocal = "";
    private string nombreUsuarioLocal = "";
    private List<string> historialLocal = new List<string>();
    private Dictionary<string, List<string>> historialEquiposCache = new Dictionary<string, List<string>>();

    private const string PREF_USUARIO_ID = "VR_UsuarioID_Local";
    private const string PREF_USUARIO_NOMBRE = "VR_NombreUsuario_Local";
    private const string PREF_SALDO_RESPALDO = "VR_Saldo_Respaldo";

    // Variables internas ocultas al jugador
    private EstadioData estadioElegido;
    private string equipoAzul;
    private string equipoBlanco;
    private List<int> secuenciaOculta = new List<int>(); // Guarda índices 0, 1, 2 o 3 (correspondientes a videos 1..4)
    private int indiceVideoActual = 0;

    private int golesAzul = 0;
    private int golesBlanco = 0;
    private int apuestaJugador = -1; // 0 = Azul, 1 = Empate, 2 = Blanco
    private bool partidoEnCurso = false;

    void Start()
    {
        ActualizarUIApuestaYSaldo();

        // Ocultar paneles que no deben verse al inicio
        if (panelApuestas != null) panelApuestas.SetActive(true);
        if (panelMarcador != null) panelMarcador.SetActive(false);
        if (panelFinPartido != null) panelFinPartido.SetActive(false);
        if (panelResultadoAnimado != null) panelResultadoAnimado.gameObject.SetActive(false);
        if (podios != null)
        {
            foreach (GameObject podio in podios)
            {
                if (podio != null) podio.SetActive(false);
            }
        }

        // 1. Generar escenario y secuencia de videos en hilo secundario, y luego preparar video e historiales
        StartCoroutine(InicializarEscenarioEnHiloSecundarioCoroutine());

        // 2. Inicializa identidad local y sincroniza con Firestore
        InicializarUsuarioYFirestore();
    }

    void Update()
    {
        if (!partidoEnCurso && panelApuestas != null && panelApuestas.activeSelf)
        {
            ProcesarAjusteContinuoPorMirada();
        }
    }

    private IEnumerator InicializarEscenarioEnHiloSecundarioCoroutine()
    {
        int cantidadEstadios = estadios != null ? estadios.Length : 0;
        int cantidadEquipos = nombresEquipos != null ? nombresEquipos.Length : 0;
        int cantidadVideos = Math.Max(1, totalVideosPorPartido);

        Task<EscenarioAleatorioResultado> tareaAleatoria = Task.Run(() =>
            GenerarEscenarioYSecuenciaEnHilo(cantidadEstadios, cantidadEquipos, cantidadVideos)
        );

        while (!tareaAleatoria.IsCompleted)
        {
            yield return null;
        }

        if (tareaAleatoria.IsFaulted || tareaAleatoria.IsCanceled)
        {
            Debug.LogWarning("Error en hilo secundario de aleatoriedad: " + tareaAleatoria.Exception?.GetBaseException().Message);
            AplicarEscenarioFallbackMainThread();
        }
        else
        {
            AplicarResultadoEscenarioMainThread(tareaAleatoria.Result);
        }

        // Cargar historiales de los equipos elegidos desde web/caché
        CargarHistorialesEquiposActuales();

        // Precargar el primer video y pausarlo en un frame visible
        PrepararPrimerVideoEnPausa();
    }

    private EscenarioAleatorioResultado GenerarEscenarioYSecuenciaEnHilo(int cantidadEstadios, int cantidadEquipos, int cantidadVideos)
    {
        System.Random rng = new System.Random(Guid.NewGuid().GetHashCode());

        int idxEstadio = cantidadEstadios > 0 ? rng.Next(0, cantidadEstadios) : -1;

        int idxAzul = -1;
        int idxBlanco = -1;
        if (cantidadEquipos >= 2)
        {
            idxAzul = rng.Next(0, cantidadEquipos);
            do
            {
                idxBlanco = rng.Next(0, cantidadEquipos);
            } while (idxBlanco == idxAzul);
        }
        else if (cantidadEquipos == 1)
        {
            idxAzul = 0;
            idxBlanco = 0;
        }

        // Selecciona 'cantidadVideos' (ej. 6) videos al azar del 1 al 4 -> índices internos 0..3
        List<int> secuencia = new List<int>(cantidadVideos);
        for (int i = 0; i < cantidadVideos; i++)
        {
            int videoDelUnoAlCuatro = rng.Next(1, 5); // 1, 2, 3 o 4
            secuencia.Add(videoDelUnoAlCuatro - 1);   // 0, 1, 2 o 3
        }

        return new EscenarioAleatorioResultado
        {
            indiceEstadio = idxEstadio,
            indiceAzul = idxAzul,
            indiceBlanco = idxBlanco,
            secuenciaVideos = secuencia
        };
    }

    private void AplicarResultadoEscenarioMainThread(EscenarioAleatorioResultado resultado)
    {
        if (estadios != null && resultado.indiceEstadio >= 0 && resultado.indiceEstadio < estadios.Length)
        {
            estadioElegido = estadios[resultado.indiceEstadio];
        }
        else
        {
            estadioElegido = null;
        }

        if (nombresEquipos != null && nombresEquipos.Length > 0)
        {
            int idxAzul = Mathf.Clamp(resultado.indiceAzul, 0, nombresEquipos.Length - 1);
            int idxBlanco = Mathf.Clamp(resultado.indiceBlanco, 0, nombresEquipos.Length - 1);
            equipoAzul = nombresEquipos[idxAzul];
            equipoBlanco = nombresEquipos[idxBlanco];
        }
        else
        {
            equipoAzul = "Equipo Azul";
            equipoBlanco = "Equipo Blanco";
        }

        secuenciaOculta.Clear();
        if (resultado.secuenciaVideos != null)
        {
            secuenciaOculta.AddRange(resultado.secuenciaVideos);
        }

        ActualizarTextosEscenarioEnUI();
    }

    private void AplicarEscenarioFallbackMainThread()
    {
        if (estadios != null && estadios.Length > 0)
            estadioElegido = estadios[0];

        if (nombresEquipos != null && nombresEquipos.Length >= 2)
        {
            equipoAzul = nombresEquipos[0];
            equipoBlanco = nombresEquipos[1];
        }

        secuenciaOculta.Clear();
        for (int i = 0; i < Math.Max(1, totalVideosPorPartido); i++)
        {
            secuenciaOculta.Add(i % 4);
        }

        ActualizarTextosEscenarioEnUI();
    }

    private void ActualizarTextosEscenarioEnUI()
    {
        if (txtEstadio != null && estadioElegido != null)
            txtEstadio.text = "Estadio: " + estadioElegido.nombreEstadio;

        if (txtEnfrentamiento != null)
            txtEnfrentamiento.text = $"<color=#38B6FF>{equipoAzul}</color>  VS  <color=#FFFFFF>{equipoBlanco}</color>";

        if (txtConsejoNPC != null)
            txtConsejoNPC.text = $"¿Ayuda para elegir entre {equipoAzul} y {equipoBlanco}?";
    }

    private void PrepararPrimerVideoEnPausa()
    {
        if (videoPlayer != null && estadioElegido != null &&
            estadioElegido.videos != null && estadioElegido.videos.Length > 0 &&
            secuenciaOculta.Count > 0)
        {
            int idxClip = Mathf.Clamp(secuenciaOculta[0], 0, estadioElegido.videos.Length - 1);
            if (estadioElegido.videos[idxClip] != null)
            {
                videoPlayer.loopPointReached -= AlTerminarVideo;
                videoPlayer.loopPointReached += AlTerminarVideo;
                videoPlayer.clip = estadioElegido.videos[idxClip];
                videoPlayer.isLooping = false;
                videoPlayer.prepareCompleted += (vp) =>
                {
                    vp.time = 0.2f; // Salta cualquier frame vacío o negro al inicio
                    vp.Play();
                    StartCoroutine(PausarCuandoSeVea(vp));
                };
                videoPlayer.Prepare();
            }
        }
    }

    private IEnumerator CargarHistorialEquiposDesdeWebCoroutine()
    {
        if (string.IsNullOrWhiteSpace(urlHistorialEquiposWeb))
        {
            if (PlayerPrefs.HasKey(PREF_HISTORIAL_WEB_CACHE))
                ProcesarJsonHistorialEquipos(PlayerPrefs.GetString(PREF_HISTORIAL_WEB_CACHE));
            yield break;
        }

        using (UnityWebRequest request = UnityWebRequest.Get(urlHistorialEquiposWeb.Trim()))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(request.downloadHandler.text))
            {
                string json = request.downloadHandler.text;
                PlayerPrefs.SetString(PREF_HISTORIAL_WEB_CACHE, json);
                PlayerPrefs.Save();
                ProcesarJsonHistorialEquipos(json);
            }
            else if (PlayerPrefs.HasKey(PREF_HISTORIAL_WEB_CACHE))
            {
                ProcesarJsonHistorialEquipos(PlayerPrefs.GetString(PREF_HISTORIAL_WEB_CACHE));
            }
        }
    }

    private void ProcesarJsonHistorialEquipos(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            HistorialEquiposWebResponse data = JsonUtility.FromJson<HistorialEquiposWebResponse>(json);
            if (data == null || data.equipos == null) return;

            foreach (EquipoHistorialData eq in data.equipos)
            {
                if (eq == null || string.IsNullOrWhiteSpace(eq.nombreEquipo)) continue;

                List<string> lineas = new List<string>();
                if (eq.ultimosCinco != null)
                {
                    int limite = Math.Min(5, eq.ultimosCinco.Count);
                    for (int i = 0; i < limite; i++)
                    {
                        PartidoHistorialItem item = eq.ultimosCinco[i];
                        if (item != null)
                            lineas.Add($"vs {item.rival}: {item.resultado}");
                    }
                }

                string clave = NormalizarClaveEquipo(eq.nombreEquipo);
                if (!string.IsNullOrEmpty(clave) && lineas.Count > 0)
                {
                    historialEquiposCache[clave] = lineas;
                }
            }

            RefrescarTextosEquiposEnUI();
        }
        catch (Exception e)
        {
            Debug.LogWarning("Error al parsear JSON de historial web: " + e.Message);
        }
    }

    private void CargarHistorialesEquiposActuales()
    {
        RefrescarTextosEquiposEnUI();

        string claveAzul = NormalizarClaveEquipo(equipoAzul);
        string claveBlanco = NormalizarClaveEquipo(equipoBlanco);

        bool faltaAzul = string.IsNullOrEmpty(claveAzul) || !historialEquiposCache.ContainsKey(claveAzul);
        bool faltaBlanco = string.IsNullOrEmpty(claveBlanco) || !historialEquiposCache.ContainsKey(claveBlanco);

        if (faltaAzul || faltaBlanco)
        {
            StartCoroutine(CargarHistorialEquiposDesdeWebCoroutine());
        }
    }

    private void RefrescarTextosEquiposEnUI()
    {
        if (txtHistorialEquipoIzquierdo != null)
            txtHistorialEquipoIzquierdo.text = FormatearHistorialEquipo(equipoAzul);

        if (txtHistorialEquipoDerecho != null)
            txtHistorialEquipoDerecho.text = FormatearHistorialEquipo(equipoBlanco);
    }

    private string NormalizarClaveEquipo(string nombreEquipo)
    {
        if (string.IsNullOrWhiteSpace(nombreEquipo))
            return string.Empty;

        string limpio = nombreEquipo.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder(limpio.Length);

        foreach (char c in limpio)
        {
            UnicodeCategory categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private string FormatearHistorialEquipo(string nombreEquipo)
    {
        if (string.IsNullOrWhiteSpace(nombreEquipo)) return "";

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"Historial {nombreEquipo}");

        string clave = NormalizarClaveEquipo(nombreEquipo);
        if (!string.IsNullOrEmpty(clave) &&
            historialEquiposCache.TryGetValue(clave, out List<string> lista) &&
            lista.Count > 0)
        {
            int limite = Math.Min(5, lista.Count);
            for (int i = 0; i < limite; i++)
            {
                sb.AppendLine($"• {lista[i]}");
            }
        }
        else
        {
            sb.AppendLine("• Cargando historial...");
        }

        return sb.ToString();
    }

    public void ConsultarAyudaNPCGemini()
    {
        if (consultandoGemini) return;

        if (txtConsejoNPC != null)
            txtConsejoNPC.text = $"Revisando historial de {equipoAzul} y {equipoBlanco}...";

        if (string.IsNullOrWhiteSpace(geminiApiKey))
        {
            if (txtConsejoNPC != null)
                txtConsejoNPC.text = "Falta configurar la API Key de Gemini en el Inspector.";
            return;
        }

        StartCoroutine(EnviarConsultaGeminiCoroutine());
    }

    private string ObtenerUltimosPartidosTexto(string nombreEquipo, int cantidad)
    {
        if (string.IsNullOrWhiteSpace(nombreEquipo))
            return "Sin datos";

        string clave = NormalizarClaveEquipo(nombreEquipo);
        if (string.IsNullOrEmpty(clave) ||
            !historialEquiposCache.TryGetValue(clave, out List<string> lista) ||
            lista == null || lista.Count == 0)
        {
            return "Sin historial reciente registrado";
        }

        int limite = Math.Min(Math.Max(0, cantidad), lista.Count);
        List<string> ultimos = new List<string>(limite);
        for (int i = 0; i < limite; i++)
        {
            ultimos.Add(lista[i]);
        }
        return string.Join(" | ", ultimos);
    }

    private IEnumerator EnviarConsultaGeminiCoroutine()
    {
        consultandoGemini = true;

        string histAzul = ObtenerUltimosPartidosTexto(equipoAzul, maxPartidosHistorialNPC);
        string histBlanco = ObtenerUltimosPartidosTexto(equipoBlanco, maxPartidosHistorialNPC);

        string prompt =
            $"Responde en UNA sola oración corta (máximo 18 palabras), en español, sin comillas ni asteriscos. " +
            $"Empieza con 'Hola viajero, yo recomendaría ' seguido del equipo o 'Empate' y un motivo breve de su historial reciente. " +
            $"Ejemplo de estilo: Hola viajero, yo recomendaría Alemania porque le ganó a Inglaterra hace poco. " +
            $"Partido: {equipoAzul} vs {equipoBlanco}. " +
            $"Historial {equipoAzul}: {histAzul}. " +
            $"Historial {equipoBlanco}: {histBlanco}.";

        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{modeloGemini}:generateContent?key={geminiApiKey.Trim()}";

        GeminiRequest payload = new GeminiRequest
        {
            contents = new[]
            {
                new GeminiContent
                {
                    parts = new[] { new GeminiPart { text = prompt } }
                }
            }
        };

        string jsonBody = JsonUtility.ToJson(payload);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("Error al consultar Gemini: " + request.error + " | " + request.downloadHandler.text);
                if (txtConsejoNPC != null)
                    txtConsejoNPC.text = "No pude consultar ahora mismo. ¡Intenta de nuevo!";
            }
            else
            {
                string respuestaTexto = ExtraerTextoGemini(request.downloadHandler.text);
                if (txtConsejoNPC != null)
                {
                    txtConsejoNPC.text = string.IsNullOrWhiteSpace(respuestaTexto)
                        ? "En base a su historial, ¡ve por el que llegue más encendido!"
                        : respuestaTexto.Trim();
                }
            }
        }

        consultandoGemini = false;
    }

    private string ExtraerTextoGemini(string jsonResponse)
    {
        if (string.IsNullOrEmpty(jsonResponse)) return "";
        try
        {
            GeminiResponse resp = JsonUtility.FromJson<GeminiResponse>(jsonResponse);
            if (resp != null && resp.candidates != null && resp.candidates.Length > 0 &&
                resp.candidates[0].content != null && resp.candidates[0].content.parts != null &&
                resp.candidates[0].content.parts.Length > 0)
            {
                return resp.candidates[0].content.parts[0].text;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Error al leer respuesta de Gemini: " + e.Message);
        }
        return "";
    }

    private void RegistrarResultadoEnEquiposFirestore(int golesA, int golesB)
    {
        // El historial de 5 partidos por equipo se mantiene fijo desde la fuente web.
    }

    private void CargarPodioUsuarios()
    {
        if (txtPodioUsuarios == null) return;

        if (!firestoreListo || db == null)
        {
            txtPodioUsuarios.text = "Podio de usuarios\nCargando Firestore...";
            return;
        }

        db.Collection("usuarios").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null)
            {
                txtPodioUsuarios.text = "Podio de usuarios\nNo se pudo cargar el ranking";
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

            txtPodioUsuarios.text = sb.ToString();
        });
    }

    void ProcesarAjusteContinuoPorMirada()
    {
        if (rayoMirada == null || rayoMirada.BotonActual == null) return;
        if (Time.time < proximoAjuste) return;

        if (rayoMirada.BotonActual == btnAumentarApuesta)
        {
            proximoAjuste = Time.time + intervaloAjusteMirada;
            AumentarApuestaUnaVez();
        }
        else if (rayoMirada.BotonActual == btnDisminuirApuesta)
        {
            proximoAjuste = Time.time + intervaloAjusteMirada;
            DisminuirApuestaUnaVez();
        }
    }

    private void RegistrarAciertoEnEstadio(string nombreEstadioActual)
    {
        if (!firestoreListo || db == null || string.IsNullOrWhiteSpace(nombreEstadioActual)) return;

        db.Collection("Estadios").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null) return;

            foreach (DocumentSnapshot doc in task.Result.Documents)
            {
                var datos = doc.ToDictionary();
                if (datos == null) continue;

                string nombreDoc = "";
                if (datos.ContainsKey("nombreEstadio"))
                    nombreDoc = datos["nombreEstadio"]?.ToString() ?? "";
                else if (datos.ContainsKey("Pais / Estadio"))
                    nombreDoc = datos["Pais / Estadio"]?.ToString() ?? "";

                if (!string.IsNullOrEmpty(nombreDoc) &&
                    nombreDoc.IndexOf(nombreEstadioActual, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    doc.Reference.UpdateAsync("ApuestasAcertadas", FieldValue.Increment(1))
                        .ContinueWithOnMainThread(_ => CargarTablaEstadiosConMasAciertos());
                    return;
                }
            }

            CargarTablaEstadiosConMasAciertos();
        });
    }

    private void CargarTablaEstadiosConMasAciertos()
    {
        if (txtEstadiosMasAciertos == null) return;

        if (!firestoreListo || db == null)
        {
            txtEstadiosMasAciertos.text = "Estadios con más aciertos\nCargando Firestore...";
            return;
        }

        db.Collection("Estadios").GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (!task.IsCompleted || task.IsFaulted || task.Result == null)
            {
                txtEstadiosMasAciertos.text = "Estadios con más aciertos\nNo se pudieron cargar los datos";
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

            txtEstadiosMasAciertos.text = sb.ToString();
        });
    }

    public void AumentarApuestaUnaVez()
    {
        if (saldo <= 0) apuestaActual = 0;
        else apuestaActual = Mathf.Min(saldo, apuestaActual + pasoApuesta);
        ActualizarUIApuestaYSaldo();
    }

    public void DisminuirApuestaUnaVez()
    {
        if (saldo <= 0) apuestaActual = 0;
        else
        {
            int minimoPermitido = Mathf.Min(apuestaMinima, saldo);
            apuestaActual = Mathf.Max(minimoPermitido, apuestaActual - pasoApuesta);
        }
        ActualizarUIApuestaYSaldo();
    }

    public void ActualizarUIApuestaYSaldo()
    {
        if (apuestaActual > saldo)
            apuestaActual = saldo > 0 ? Mathf.Min(apuestaMinima, saldo) : 0;

        if (txtSaldoDisponible != null)
            txtSaldoDisponible.text = $"{saldo}";

        if (txtMontoApuesta != null)
            txtMontoApuesta.text = $"{apuestaActual}";
    }

    void InicializarUsuarioYFirestore()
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
        }

        nombreUsuarioLocal = PlayerPrefs.GetString(PREF_USUARIO_NOMBRE, "");
        if (string.IsNullOrEmpty(nombreUsuarioLocal))
        {
            string sufijo = usuarioIdLocal.Length >= 4 ? usuarioIdLocal.Substring(usuarioIdLocal.Length - 4) : usuarioIdLocal;
            nombreUsuarioLocal = "Jugador_" + sufijo;
            PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, nombreUsuarioLocal);
        }

        bool yaTeniaUsuarioLocal = PlayerPrefs.HasKey(PREF_SALDO_RESPALDO);
        saldo = yaTeniaUsuarioLocal ? PlayerPrefs.GetInt(PREF_SALDO_RESPALDO, 5000) : 5000;
        if (!yaTeniaUsuarioLocal)
        {
            PlayerPrefs.SetInt(PREF_SALDO_RESPALDO, saldo);
        }
        PlayerPrefs.Save();

        ActualizarUIApuestaYSaldo();
        ActualizarTextoHistorialUI();
        RefrescarTextosEquiposEnUI();

        if (!usarFirestoreEnAndroid)
        {
            firestoreListo = false;
            return;
        }

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                try
                {
                    db = FirebaseFirestore.DefaultInstance;
                    firestoreListo = true;
                    CargarOCrearUsuarioEnFirestore();
                    CargarTablaEstadiosConMasAciertos();
                    CargarPodioUsuarios();
                    CargarHistorialesEquiposActuales();
                }
                catch (Exception e)
                {
                    Debug.LogError("Error al inicializar Firestore: " + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("Dependencias de Firebase no disponibles: " + task.Result);
            }
        });
    }

    private void CargarOCrearUsuarioEnFirestore()
    {
        if (!firestoreListo || db == null || string.IsNullOrEmpty(usuarioIdLocal)) return;

        DocumentReference docRef = db.Collection("usuarios").Document(usuarioIdLocal);

        docRef.GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled || !task.Result.Exists)
            {
                saldo = 5000;
                PlayerPrefs.SetInt(PREF_SALDO_RESPALDO, saldo);
                PlayerPrefs.Save();

                GuardarUsuarioEnFirestore();
                ActualizarUIApuestaYSaldo();
                CargarHistorialesEquiposActuales();
                CargarTablaEstadiosConMasAciertos();
                CargarPodioUsuarios();
                return;
            }

            var datos = task.Result.ToDictionary();
            if (datos != null)
            {
                if (datos.ContainsKey("saldo"))
                {
                    saldo = Convert.ToInt32(datos["saldo"]);
                }
                else if (datos.ContainsKey("Fichas"))
                {
                    saldo = Convert.ToInt32(datos["Fichas"]);
                }

                if (datos.ContainsKey("username") && !string.IsNullOrWhiteSpace(datos["username"]?.ToString()))
                {
                    nombreUsuarioLocal = datos["username"].ToString();
                    PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, nombreUsuarioLocal);
                }

                PlayerPrefs.SetInt(PREF_SALDO_RESPALDO, saldo);
                PlayerPrefs.Save();
            }

            ActualizarUIApuestaYSaldo();
            CargarHistorialRecienteDesdeFirestore();
            CargarPodioUsuarios();
            CargarTablaEstadiosConMasAciertos();
            CargarHistorialesEquiposActuales();
        });
    }

    private void GuardarUsuarioEnFirestore()
    {
        PlayerPrefs.SetInt(PREF_SALDO_RESPALDO, saldo);
        PlayerPrefs.SetString(PREF_USUARIO_NOMBRE, nombreUsuarioLocal);
        PlayerPrefs.Save();

        if (!firestoreListo || db == null || string.IsNullOrEmpty(usuarioIdLocal)) return;

        Dictionary<string, object> dataUsuario = new Dictionary<string, object>
        {
            { "userId", usuarioIdLocal },
            { "username", nombreUsuarioLocal },
            { "saldo", saldo },
            { "ultimaActualizacion", FieldValue.ServerTimestamp }
        };

        db.Collection("usuarios").Document(usuarioIdLocal)
            .SetAsync(dataUsuario, SetOptions.MergeAll)
            .ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted)
                    Debug.LogWarning("No se pudo guardar usuario en Firestore: " + t.Exception?.Message);
            });
    }

    private void RegistrarApuestaEnHistorial(string nombreApuesta, bool acerto, int montoApostado, int saldoFinal)
    {
        string estadoTexto = acerto ? "Correcto" : "Falló";
        string estadioNombre = estadioElegido != null ? estadioElegido.nombreEstadio : "Estadio";
        string resumenLinea = $"{estadioNombre} | {equipoAzul} vs {equipoBlanco} | Apostó: {nombreApuesta} ({montoApostado}) | {estadoTexto} | Saldo: {saldoFinal}";

        historialLocal.Insert(0, resumenLinea);
        if (historialLocal.Count > 10)
            historialLocal.RemoveAt(historialLocal.Count - 1);

        ActualizarTextoHistorialUI();

        if (!firestoreListo || db == null || string.IsNullOrEmpty(usuarioIdLocal)) return;

        Dictionary<string, object> registro = new Dictionary<string, object>
        {
            { "username", nombreUsuarioLocal },
            { "estadio", estadioNombre },
            { "equipoAzul", equipoAzul },
            { "equipoBlanco", equipoBlanco },
            { "enfrentamiento", $"{equipoAzul} vs {equipoBlanco}" },
            { "apuesta", nombreApuesta },
            { "montoApostado", montoApostado },
            { "acerto", acerto },
            { "resultado", estadoTexto },
            { "saldoActual", saldoFinal },
            { "fecha", FieldValue.ServerTimestamp }
        };

        db.Collection("usuarios")
            .Document(usuarioIdLocal)
            .Collection("historialApuestas")
            .AddAsync(registro)
            .ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted)
                    Debug.LogWarning("No se pudo guardar historial en Firestore: " + t.Exception?.Message);
            });
    }

    private void CargarHistorialRecienteDesdeFirestore()
    {
        if (!firestoreListo || db == null || string.IsNullOrEmpty(usuarioIdLocal)) return;

        db.Collection("usuarios")
            .Document(usuarioIdLocal)
            .Collection("historialApuestas")
            .OrderByDescending("fecha")
            .Limit(8)
            .GetSnapshotAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (!task.IsCompleted || task.IsFaulted || task.Result == null) return;

                historialLocal.Clear();
                foreach (DocumentSnapshot doc in task.Result.Documents)
                {
                    var d = doc.ToDictionary();
                    string est = d.ContainsKey("estadio") ? d["estadio"].ToString() : "Estadio";
                    string enf = d.ContainsKey("enfrentamiento") ? d["enfrentamiento"].ToString() : $"{equipoAzul} vs {equipoBlanco}";
                    string ap = d.ContainsKey("apuesta") ? d["apuesta"].ToString() : "-";
                    string res = d.ContainsKey("resultado") ? d["resultado"].ToString() : "-";
                    string sal = d.ContainsKey("saldoActual") ? d["saldoActual"].ToString() : saldo.ToString();

                    historialLocal.Add($"{est} | {enf} | Apostó: {ap} | {res} | Saldo: {sal}");
                }

                ActualizarTextoHistorialUI();
            });
    }

    private void ActualizarTextoHistorialUI()
    {
        if (txtHistorialApuestas == null) return;

        if (historialLocal.Count == 0)
        {
            txtHistorialApuestas.text = "Historial de apuestas:\nAún no hay apuestas registradas.";
            return;
        }

        txtHistorialApuestas.text = "Historial de apuestas:\n" + string.Join("\n", historialLocal);
    }

    IEnumerator PausarCuandoSeVea(VideoPlayer vp)
    {
        yield return new WaitForSeconds(0.15f);
        if (!partidoEnCurso)
        {
            vp.Pause();
        }
    }

    public void SeleccionarApuestaAzul()
    {
        apuestaJugador = 0;
        if (btnEmpate != null) btnEmpate.Deseleccionar();
        if (btnBlanco != null) btnBlanco.Deseleccionar();
    }

    public void SeleccionarApuestaEmpate()
    {
        apuestaJugador = 1;
        if (btnAzul != null) btnAzul.Deseleccionar();
        if (btnBlanco != null) btnBlanco.Deseleccionar();
    }

    public void SeleccionarApuestaBlanco()
    {
        apuestaJugador = 2;
        if (btnAzul != null) btnAzul.Deseleccionar();
        if (btnEmpate != null) btnEmpate.Deseleccionar();
    }

    public void BotonIniciarPartido()
    {
        if (apuestaJugador == -1)
        {
            if (btnIniciar != null)
                btnIniciar.Deseleccionar();
            return;
        }

        if (saldo < apuestaActual || apuestaActual <= 0)
        {
            if (btnIniciar != null)
                btnIniciar.Deseleccionar();
            return;
        }

        if (partidoEnCurso || secuenciaOculta == null || secuenciaOculta.Count == 0) return;

        // Descuenta el monto apostado una sola vez al iniciar
        saldo -= apuestaActual;
        ActualizarUIApuestaYSaldo();
        GuardarUsuarioEnFirestore();

        partidoEnCurso = true;
        golesAzul = 0;
        golesBlanco = 0;
        indiceVideoActual = 0;

        if (panelApuestas != null) panelApuestas.SetActive(false);
        if (panelMarcador != null) panelMarcador.SetActive(true);
        ActualizarTextoMarcador();

        if (musicaFondo != null)
            musicaFondo.Stop();

        if (audioSource != null && sonidoInicioPartido != null)
            audioSource.PlayOneShot(sonidoInicioPartido);

        if (videoPlayer != null && estadioElegido != null &&
            estadioElegido.videos != null && estadioElegido.videos.Length > 0)
        {
            int idxClip = Mathf.Clamp(secuenciaOculta[0], 0, estadioElegido.videos.Length - 1);
            if (estadioElegido.videos[idxClip] != null)
            {
                videoPlayer.clip = estadioElegido.videos[idxClip];
                videoPlayer.Play();
            }
        }
    }

    void AlTerminarVideo(VideoPlayer vp)
    {
        if (!partidoEnCurso || secuenciaOculta == null || indiceVideoActual >= secuenciaOculta.Count) return;

        int tipoVideo = secuenciaOculta[indiceVideoActual];
        if (tipoVideo == 0) golesAzul++;
        else if (tipoVideo == 1) golesBlanco++;
        ActualizarTextoMarcador();

        indiceVideoActual++;

        if (indiceVideoActual < secuenciaOculta.Count &&
            estadioElegido != null && estadioElegido.videos != null && estadioElegido.videos.Length > 0)
        {
            int idxClip = Mathf.Clamp(secuenciaOculta[indiceVideoActual], 0, estadioElegido.videos.Length - 1);
            if (estadioElegido.videos[idxClip] != null)
            {
                videoPlayer.clip = estadioElegido.videos[idxClip];
                videoPlayer.Play();
                return;
            }
        }

        partidoEnCurso = false;
        if (videoPlayer != null) videoPlayer.Pause();
        StartCoroutine(SecuenciaFinDePartido());
    }

    void ActualizarTextoMarcador()
    {
        if (txtMarcador != null)
            txtMarcador.text = $"<color=#38B6FF>{golesAzul}</color> - <color=#FFFFFF>{golesBlanco}</color>";
    }

    IEnumerator SecuenciaFinDePartido()
    {
        if (audioSource != null && sonidoSilbatoFinal != null)
            audioSource.PlayOneShot(sonidoSilbatoFinal);

        if (panelFinPartido != null)
            panelFinPartido.SetActive(true);

        yield return new WaitForSeconds(2.0f);

        if (panelMarcador != null)
            panelMarcador.SetActive(false);

        if (panelFinPartido != null)
            panelFinPartido.SetActive(false);

        int resultadoReal = 1; // Por defecto empate
        if (golesAzul > golesBlanco)
            resultadoReal = 0;
        else if (golesBlanco > golesAzul)
            resultadoReal = 2;

        bool acertoApuesta = (apuestaJugador == resultadoReal);
        int gananciaTotal = apuestaActual * 2;

        if (acertoApuesta)
        {
            saldo += gananciaTotal;
        }

        if (apuestaActual > saldo)
        {
            apuestaActual = saldo > 0 ? Mathf.Min(apuestaMinima, saldo) : 0;
        }

        if (txtResultadoApuesta != null)
        {
            txtResultadoApuesta.text = acertoApuesta ? "¡Sí acertaste!" : "No acertaste";
        }

        if (txtDetalleSaldoResultado != null)
        {
            if (acertoApuesta)
            {
                txtDetalleSaldoResultado.text = $"Has ganado {gananciaTotal}. Saldo actual: {saldo}";
            }
            else
            {
                txtDetalleSaldoResultado.text = $"Perdiste. Saldo actual: {saldo}";
            }
        }

        ActualizarUIApuestaYSaldo();

        string estadioActualNombre = estadioElegido != null ? estadioElegido.nombreEstadio : "";
        if (acertoApuesta)
        {
            RegistrarAciertoEnEstadio(estadioActualNombre);
        }
        else
        {
            CargarTablaEstadiosConMasAciertos();
        }

        string nombreApuestaElegida = apuestaJugador == 0 ? equipoAzul : (apuestaJugador == 1 ? "Empate" : equipoBlanco);
        RegistrarApuestaEnHistorial(nombreApuestaElegida, acertoApuesta, apuestaActual, saldo);
        GuardarUsuarioEnFirestore();
        RegistrarResultadoEnEquiposFirestore(golesAzul, golesBlanco);
        CargarPodioUsuarios();

        if (musicaFondo != null)
            musicaFondo.Play();

        if (panelResultadoAnimado != null)
        {
            panelResultadoAnimado.gameObject.SetActive(true);
            Vector2 posFinal = panelResultadoAnimado.anchoredPosition;
            Vector2 posInicio = posFinal + new Vector2(0, distanciaInicioBajada);
            float tiempo = 0f;

            while (tiempo < duracionBajadaResultado)
            {
                tiempo += Time.deltaTime;
                float progreso = Mathf.SmoothStep(0f, 1f, tiempo / duracionBajadaResultado);
                panelResultadoAnimado.anchoredPosition = Vector2.Lerp(posInicio, posFinal, progreso);
                yield return null;
            }
            panelResultadoAnimado.anchoredPosition = posFinal;

            yield return new WaitForSeconds(pausaAntesDePodios);
        }

        if (podios != null)
        {
            foreach (GameObject podio in podios)
            {
                if (podio != null)
                    podio.SetActive(true);
            }
        }
    }

    public void VolverAlMenu()
    {
        SceneManager.LoadScene(nombreEscenaMenu);
    }

    public void ReiniciarEscena()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}