using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
using TMPro;
using Firebase;
using Firebase.Extensions;
using Firebase.Firestore;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading.Tasks;

[Serializable]
public class PartidoInfo
{
    public string nombrePartido;      // Ej: "Partido 1: Brick FC vs Minifig Utd"
    public string equipoLocal;        // Ej: "Brick FC"
    public string equipoVisita;       // Ej: "Minifig Utd"
    [TextArea] public string estadisticas; // Estadísticas del enfrentamiento
    public int probabilidadLocal;     // Porcentaje de probabilidad del Local (0 a 100)
}

[Serializable]
public class ListaPartidosWeb
{
    public List<PartidoInfo> partidos;
}

[Serializable]
public class ChatRequest
{
    public string model;
    public int max_tokens;
    public ChatMessage[] messages;
}

[Serializable]
public class ChatMessage
{
    public string role;
    public string content;
}

[Serializable]
public class ChatResponse
{
    public ChatChoice[] choices;
}

[Serializable]
public class ChatChoice
{
    public ChatMessage message;
}

public class QuinielaMVP : MonoBehaviour
{
    [Header("Referencias de Textos UI")]
    public TMP_Text txtSaldo;
    public TMP_Text txtApuesta;
    public TMP_Text txtMarcador;
    public TMP_Text txtRespuestaIAYPodio;
    public TMP_Text txtPartidoActual;

    [Header("Configuración de Partidos (Demo)")]
    public List<PartidoInfo> partidos = new List<PartidoInfo>();
    private int indicePartido = 0;

    [Header("Video del Estadio (Opcional)")]
    public VideoPlayer videoEstadio;

    // Constantes fijas para las rutas y el modelo activo de Groq
    private const string URL_ESTADISTICAS = "https://gary-ing.github.io/quiniela-stats/estadisticas.json";
    private const string URL_GROQ_API = "https://api.groq.com/openai/v1/chat/completions";
    private const string MODELO_IA = "openai/gpt-oss-120b";

    // Campo visible en el Inspector para no exponer la clave en GitHub
    [Header("Configuración de API IA")]
    [SerializeField] private string apiKey = "";

    // Variables de juego
    private int saldo = 5000;
    private int apuestaActual = 500;
    private string bandoElegido = "Local"; // "Local" o "Visita"
    private int partidosApostados = 0;
    private int partidosGanados = 0;
    private string deviceId;

    // Firebase Firestore (Práctica 3)
    private FirebaseFirestore db;
    private bool firebaseListo = false;

    // Concurrencia (Práctica 1)
    private ConcurrentQueue<string> colaMensajesUI = new ConcurrentQueue<string>();

    void Awake()
    {
        // Respaldo local con 2 partidos por defecto si la lista está vacía en el Inspector
        if (partidos.Count == 0)
        {
            partidos.Add(new PartidoInfo
            {
                nombrePartido = "Partido 1: Brick FC vs Minifig Utd",
                equipoLocal = "Brick FC",
                equipoVisita = "Minifig Utd",
                estadisticas = "Racha: Local 4G-1P (2.4 goles/p) | Visita 1G-4P (0.8 goles/p)",
                probabilidadLocal = 70
            });

            partidos.Add(new PartidoInfo
            {
                nombrePartido = "Partido 2: Real Construcción vs Atlético Bloque",
                equipoLocal = "Real Construcción",
                equipoVisita = "Atlético Bloque",
                estadisticas = "Racha: Local 2G-3P (1.1 goles/p) | Visita 5G-0P (2.9 goles/p)",
                probabilidadLocal = 30
            });
        }
    }

    void Start()
    {
        deviceId = SystemInfo.deviceUniqueIdentifier;
        if (string.IsNullOrEmpty(deviceId) || deviceId.Length < 5)
            deviceId = "Jugador_" + UnityEngine.Random.Range(10000, 99999);

        ActualizarTextos();

        // Verificar dependencias de Google Play Services antes de usar Firestore en Android
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                try
                {
                    db = FirebaseFirestore.DefaultInstance;
                    firebaseListo = true;
                    Debug.Log("Firebase inicializado correctamente.");
                    CargarOGuardarJugadorInicial();
                }
                catch (Exception e)
                {
                    Debug.LogError("Error al instanciar Firestore: " + e.Message);
                }
            }
            else
            {
                Debug.LogError($"Dependencias Firebase no disponibles: {task.Result}");
                if (txtRespuestaIAYPodio != null)
                    txtRespuestaIAYPodio.text = "Modo local (Sin Google Play Services)";
            }
        });
    }

    void Update()
    {
        // Vaciar mensajes procesados desde hilos secundarios hacia la UI de Unity
        while (colaMensajesUI.TryDequeue(out string textoListo))
        {
            if (txtRespuestaIAYPodio != null)
                txtRespuestaIAYPodio.text = textoListo;
        }
    }

    // --- BOTONES DE INTERFAZ VR (GazeButton) ---

    public void CambiarPartido()
    {
        if (partidos.Count == 0) return;

        indicePartido = (indicePartido + 1) % partidos.Count;
        bandoElegido = "Local";

        if (txtMarcador != null)
            txtMarcador.text = "Esperando apuesta...";

        if (txtRespuestaIAYPodio != null)
            txtRespuestaIAYPodio.text = "Mira 'IA' para analizar este partido.";

        ActualizarTextos();
    }

    public void ElegirLocal()
    {
        bandoElegido = "Local";
        ActualizarTextos();
    }

    public void ElegirVisita()
    {
        bandoElegido = "Visita";
        ActualizarTextos();
    }

    public void SubirApuesta()
    {
        if (apuestaActual + 500 <= saldo)
            apuestaActual += 500;
        else
            apuestaActual = saldo > 0 ? 500 : 0;

        ActualizarTextos();
    }

    public void ConsultarIA()
    {
        if (txtRespuestaIAYPodio != null)
            txtRespuestaIAYPodio.text = "Consultando web e IA...";

        StartCoroutine(PeticionWebIA());
    }

    public void ApostarYJugar()
    {
        if (saldo < apuestaActual || apuestaActual <= 0)
        {
            if (txtMarcador != null)
                txtMarcador.text = "Saldo insuficiente";
            return;
        }

        saldo -= apuestaActual;
        partidosApostados++;
        ActualizarTextos();

        StartCoroutine(SimularPartidoCoroutine());
    }

    // --- SIMULACIÓN DE RESULTADO FINAL ---

    private IEnumerator SimularPartidoCoroutine()
    {
        if (videoEstadio != null && videoEstadio.clip != null)
            videoEstadio.Play();

        PartidoInfo actual = partidos[indicePartido];

        if (txtMarcador != null)
            txtMarcador.text = $"Jugando: {actual.equipoLocal} vs {actual.equipoVisita}...";

        yield return new WaitForSeconds(3f);

        bool ganaLocal = UnityEngine.Random.Range(0, 100) < actual.probabilidadLocal;

        int golesLocal, golesVisita;
        if (ganaLocal)
        {
            golesLocal = UnityEngine.Random.Range(2, 4);
            golesVisita = UnityEngine.Random.Range(0, 2);
        }
        else
        {
            golesLocal = UnityEngine.Random.Range(0, 2);
            golesVisita = UnityEngine.Random.Range(2, 4);
        }

        string ganadorReal = ganaLocal ? "Local" : "Visita";
        bool acerto = (bandoElegido == ganadorReal);

        if (acerto)
        {
            saldo += apuestaActual * 2;
            partidosGanados++;
        }

        if (apuestaActual > saldo)
            apuestaActual = saldo >= 500 ? 500 : saldo;

        if (txtMarcador != null)
        {
            string estado = acerto ? "¡ACERTASTE!" : "FALLASTE";
            txtMarcador.text = $"{actual.equipoLocal} {golesLocal} - {golesVisita} {actual.equipoVisita}\n{estado}";
        }

        ActualizarTextos();
        GuardarEnFirestore();
        ObtenerYCalcularPodio();
    }

    // --- PRÁCTICA 2 y 5: LECTURA DE PÁGINA PROPIA + API GROQ ---

    private IEnumerator PeticionWebIA()
    {
        // Paso 1: Obtener estadísticas actualizadas desde GitHub Pages
        using (UnityWebRequest webRequest = UnityWebRequest.Get(URL_ESTADISTICAS))
        {
            webRequest.timeout = 6;
            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    ListaPartidosWeb webData = JsonUtility.FromJson<ListaPartidosWeb>(webRequest.downloadHandler.text);
                    if (webData != null && webData.partidos != null && webData.partidos.Count > indicePartido)
                    {
                        partidos[indicePartido] = webData.partidos[indicePartido];
                        ActualizarTextos();
                        Debug.Log("Estadísticas descargadas de GitHub Pages correctamente.");
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Error al leer JSON de GitHub Pages: " + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("Aviso GitHub Pages (" + webRequest.error + "), usando datos locales.");
            }
        }

        // Paso 2: Verificar que la API Key esté configurada en el Inspector
        PartidoInfo actual = partidos[indicePartido];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Debug.LogWarning("Falta pegar la API Key de Groq en el Inspector.");
            string favorito = actual.probabilidadLocal >= 50 ? actual.equipoLocal : actual.equipoVisita;
            if (txtRespuestaIAYPodio != null)
                txtRespuestaIAYPodio.text = $"IA (Respaldo): Estadísticamente {favorito} tiene mayor ventaja.";
            yield break;
        }

        // Paso 3: Enviar datos a la API de Groq para análisis técnico (sanitizando caracteres)
        string statsLimpias = actual.estadisticas.Replace("\"", "'").Replace("\n", " ").Replace("\r", " ");
        string prompt = $"Analiza estos datos para {actual.equipoLocal} vs {actual.equipoVisita}: {statsLimpias}. Da una recomendacion en maximo 18 palabras.";

        var payload = new ChatRequest
        {
            model = MODELO_IA,
            max_tokens = 60,
            messages = new ChatMessage[]
            {
                new ChatMessage { role = "system", content = "Eres un analista tactico de futbol para VR." },
                new ChatMessage { role = "user", content = prompt }
            }
        };

        string jsonBody = JsonUtility.ToJson(payload);

        using (UnityWebRequest request = new UnityWebRequest(URL_GROQ_API, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + apiKey.Trim());
            request.timeout = 8;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                ChatResponse res = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);
                if (res != null && res.choices != null && res.choices.Length > 0 && txtRespuestaIAYPodio != null)
                {
                    txtRespuestaIAYPodio.text = "IA (Web): " + res.choices[0].message.content.Trim();
                }
            }
            else
            {
                Debug.LogWarning($"Fallo API Groq ({request.responseCode}): {request.error} -> {request.downloadHandler.text}");
                string favorito = actual.probabilidadLocal >= 50 ? actual.equipoLocal : actual.equipoVisita;
                if (txtRespuestaIAYPodio != null)
                    txtRespuestaIAYPodio.text = $"IA (Respaldo): Estadísticamente {favorito} tiene mayor ventaja.";
            }
        }
    }

    // --- PRÁCTICA 3: CLOUD FIRESTORE ---

    private void CargarOGuardarJugadorInicial()
    {
        if (!firebaseListo || db == null) return;

        db.Collection("Jugadores").Document(deviceId).GetSnapshotAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsCompleted && task.Result.Exists)
            {
                var datos = task.Result.ToDictionary();
                if (datos.ContainsKey("Fichas")) saldo = Convert.ToInt32(datos["Fichas"]);
                if (datos.ContainsKey("PartidosApostados")) partidosApostados = Convert.ToInt32(datos["PartidosApostados"]);
                if (datos.ContainsKey("PartidosGanados")) partidosGanados = Convert.ToInt32(datos["PartidosGanados"]);
                ActualizarTextos();
            }
            else
            {
                GuardarEnFirestore();
            }
            ObtenerYCalcularPodio();
        });
    }

    private void GuardarEnFirestore()
    {
        if (!firebaseListo || db == null) return;

        Dictionary<string, object> jugadorData = new Dictionary<string, object>
        {
            { "Nombre", "Equipo_" + deviceId.Substring(0, Math.Min(4, deviceId.Length)) },
            { "Fichas", saldo },
            { "PartidosApostados", partidosApostados },
            { "PartidosGanados", partidosGanados }
        };

        db.Collection("Jugadores").Document(deviceId).SetAsync(jugadorData);
    }

    // --- PRÁCTICA 1: PROGRAMACIÓN CONCURRENTE (Task.Run + ConcurrentQueue) ---

    private void ObtenerYCalcularPodio()
    {
        if (!firebaseListo || db == null) return;

        db.Collection("Jugadores").GetSnapshotAsync().ContinueWith(task =>
        {
            if (!task.IsCompleted || task.IsFaulted) return;

            List<(string nombre, int fichas)> lista = new List<(string, int)>();
            foreach (DocumentSnapshot doc in task.Result.Documents)
            {
                var d = doc.ToDictionary();
                string nom = d.ContainsKey("Nombre") ? d["Nombre"].ToString() : doc.Id;
                int fic = d.ContainsKey("Fichas") ? Convert.ToInt32(d["Fichas"]) : 0;
                lista.Add((nom, fic));
            }

            Task.Run(() =>
            {
                lista.Sort((a, b) => b.fichas.CompareTo(a.fichas));
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("--- PODIO ONLINE ---");
                for (int i = 0; i < Math.Min(3, lista.Count); i++)
                    sb.AppendLine($"{i + 1}. {lista[i].nombre}: {lista[i].fichas} BC");

                colaMensajesUI.Enqueue(sb.ToString());
            });
        });
    }

    private void ActualizarTextos()
    {
        PartidoInfo actual = partidos[indicePartido];

        if (txtPartidoActual != null)
            txtPartidoActual.text = $"{actual.nombrePartido}\n{actual.estadisticas}";

        if (txtSaldo != null)
            txtSaldo.text = $"Saldo: {saldo}";

        string nombreEquipoElegido = bandoElegido == "Local" ? actual.equipoLocal : actual.equipoVisita;
        if (txtApuesta != null)
            txtApuesta.text = $"Apuesta: {apuestaActual} ({nombreEquipoElegido})";
    }
}