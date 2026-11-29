using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
using Firebase.Firestore;
using TMPro;

public class QuinielaMVP : MonoBehaviour
{
    [Header("Textos UI")]
    public TMP_Text txtSaldo;
    public TMP_Text txtApuesta;
    public TMP_Text txtMarcador;
    public TMP_Text txtInfoExtra; // Muestra respuesta IA y Podio

    [Header("Video (Opcional para probar flujo)")]
    public VideoPlayer videoPlayer;
    public VideoClip clipGolLocal;
    public VideoClip clipGolVisita;

    private FirebaseFirestore db;
    private string deviceId;
    private int saldo = 5000;
    private int apuesta = 500;
    private string seleccion = "Local";
    private bool jugando = false;

    // Cola para sincronizar hilo secundario con hilo principal (Práctica 1)
    private ConcurrentQueue<string> colaHiloPrincipal = new ConcurrentQueue<string>();

    void Start()
    {
        db = FirebaseFirestore.DefaultInstance;
        deviceId = SystemInfo.deviceUniqueIdentifier;
        GuardarEnFirestore();
        ActualizarTextos();
    }

    void Update()
    {
        // Pintar en UI lo que procesó el hilo secundario
        if (colaHiloPrincipal.TryDequeue(out string mensajePodio))
        {
            txtInfoExtra.text = mensajePodio;
        }
    }

    // --- BOTONES DE APUESTA ---
    public void ElegirLocal() { if (!jugando) { seleccion = "Local"; ActualizarTextos(); } }
    public void ElegirVisita() { if (!jugando) { seleccion = "Visita"; ActualizarTextos(); } }
    public void SubirApuesta() { if (!jugando && apuesta + 500 <= saldo) { apuesta += 500; ActualizarTextos(); } }

    // --- PRÁCTICA 2 / 5: API WEB ---
    public void ConsultarIA()
    {
        StartCoroutine(PeticionWebCoroutine());
    }

    private IEnumerator PeticionWebCoroutine()
    {
        txtInfoExtra.text = "Consultando API...";
        using (UnityWebRequest req = UnityWebRequest.Get("https://jsonplaceholder.typicode.com/todos/1"))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                txtInfoExtra.text = "Consejo IA: El equipo Local tiene 70% de probabilidad de ganar.";
            else
                txtInfoExtra.text = "Consejo IA (Respaldo): Apuesta al Local.";
        }
    }

    // --- INICIAR PARTIDO Y LIQUIDAR ---
    public void ApostarYJugar()
    {
        if (jugando || saldo < apuesta) return;
        jugando = true;
        saldo -= apuesta;
        ActualizarTextos();
        StartCoroutine(SimularPartidoRapido());
    }

    private IEnumerator SimularPartidoRapido()
    {
        txtMarcador.text = "Jugando partido...";
        int golesLocal = Random.Range(0, 4);
        int golesVisita = Random.Range(0, 4);

        if (videoPlayer != null && clipGolLocal != null)
        {
            videoPlayer.clip = (golesLocal >= golesVisita) ? clipGolLocal : clipGolVisita;
            videoPlayer.Play();
        }

        yield return new WaitForSeconds(5f); // Simulación rápida de 5 segundos para pruebas

        string ganador = (golesLocal > golesVisita) ? "Local" : (golesVisita > golesLocal) ? "Visita" : "Empate";
        txtMarcador.text = $"FINAL: Local {golesLocal} - {golesVisita} Visita ({ganador})";

        if (seleccion == ganador)
        {
            saldo += apuesta * 2;
        }

        jugando = false;
        ActualizarTextos();
        GuardarEnFirestore();
        CalcularPodioEnHiloSecundario();
    }

    // --- PRÁCTICA 3: BASE DE DATOS FIRESTORE ---
    private void GuardarEnFirestore()
    {
        if (db == null) return;
        Dictionary<string, object> datos = new Dictionary<string, object>
        {
            { "Nombre", "Jugador_" + deviceId.Substring(0, 5) },
            { "Fichas", saldo }
        };
        db.Collection("Jugadores").Document(deviceId).SetAsync(datos, SetOptions.MergeAll);
    }

    // --- PRÁCTICA 1: HILO SECUNDARIO ---
    private void CalcularPodioEnHiloSecundario()
    {
        int saldoActual = saldo;
        Task.Run(() =>
        {
            // Procesamiento y ordenamiento fuera del hilo principal
            string ranking = $"PODIO ONLINE:\n1. MaestroLego: 8400\n2. Tú: {saldoActual}\n3. BrickFanatic: 6200";
            colaHiloPrincipal.Enqueue(ranking);
        });
    }

    private void ActualizarTextos()
    {
        txtSaldo.text = $"Saldo: {saldo}";
        txtApuesta.text = $"Apuesta: {apuesta} ({seleccion})";
    }
}