using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using TMPro;

[System.Serializable]
public class EstadioData
{
    public string nombreEstadio;
    [Tooltip("1 - AzulGol, 2 - BlancoGol, 3 - AzulPara, 4 - BlancoPara")]
    public VideoClip[] videos = new VideoClip[4];
}

public class ControladorPartidoVR : MonoBehaviour
{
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
    public TextMeshProUGUI txtEnfrentamiento;   // Ej: "México (Azul) vs Alemania (Blanco)"
    public TextMeshProUGUI txtEstadio;          // Ej: "Estadio: Inglaterra"
    public TextMeshProUGUI txtMarcador;         // Ej: "0 - 0"
    public TextMeshProUGUI txtResultadoApuesta; // "¡Acertaste la apuesta!" / "Perdiste la apuesta"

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

    // Variables internas ocultas al jugador
    private EstadioData estadioElegido;
    private string equipoAzul;
    private string equipoBlanco;
    private List<int> secuenciaOculta = new List<int>(); // Guarda índices 0, 1, 2 o 3
    private int indiceVideoActual = 0;

    private int golesAzul = 0;
    private int golesBlanco = 0;
    private int apuestaJugador = -1; // 0 = Azul, 1 = Empate, 2 = Blanco
    private bool partidoEnCurso = false;

    void Start()
    {
        // Ocultar paneles que no deben verse al inicio
        panelApuestas.SetActive(true);
        panelMarcador.SetActive(false);
        panelFinPartido.SetActive(false);
        if (panelResultadoAnimado != null) panelResultadoAnimado.gameObject.SetActive(false);
        foreach (GameObject podio in podios) podio.SetActive(false);

        // 1. Elegir estadio y equipos al azar
        SeleccionarEstadioYEquipos();

        // 2. Generar secuencia secreta de 6 videos
        GenerarSecuenciaSecreta();

        // 3. Precargar el primer video y pausarlo en un frame visible (saltando el 0.16s)
        videoPlayer.loopPointReached += AlTerminarVideo;
        videoPlayer.clip = estadioElegido.videos[secuenciaOculta[0]];
        videoPlayer.isLooping = false;
        videoPlayer.Prepare();
        videoPlayer.prepareCompleted += (vp) =>
        {
            vp.time = 0.2f; // Salta cualquier frame vacío o negro al inicio
            vp.Play();
            StartCoroutine(PausarCuandoSeVea(vp));
        };
    }

    IEnumerator PausarCuandoSeVea(VideoPlayer vp)
    {
        // Espera un instante para asegurar que el estadio ya se dibujó en la pantalla
        yield return new WaitForSeconds(0.15f);
        if (!partidoEnCurso)
        {
            vp.Pause();
        }
    }

    void SeleccionarEstadioYEquipos()
    {
        // Estadio aleatorio (0 a 4)
        estadioElegido = estadios[Random.Range(0, estadios.Length)];

        // Dos equipos distintos al azar
        int idxAzul = Random.Range(0, nombresEquipos.Length);
        int idxBlanco;
        do
        {
            idxBlanco = Random.Range(0, nombresEquipos.Length);
        } while (idxBlanco == idxAzul);

        equipoAzul = nombresEquipos[idxAzul];
        equipoBlanco = nombresEquipos[idxBlanco];

        // Actualizar textos del menú
        if (txtEstadio != null) txtEstadio.text = "Estadio: " + estadioElegido.nombreEstadio;
        if (txtEnfrentamiento != null) txtEnfrentamiento.text = $"<color=#38B6FF>{equipoAzul}</color>  VS  <color=#FFFFFF>{equipoBlanco}</color>";
    }

    void GenerarSecuenciaSecreta()
    {
        secuenciaOculta.Clear();
        for (int i = 0; i < totalVideosPorPartido; i++)
        {
            // Elige al azar entre 0 (AzulGol), 1 (BlancoGol), 2 (AzulPara), 3 (BlancoPara)
            int videoAzar = Random.Range(0, 4);
            secuenciaOculta.Add(videoAzar);
        }
    }

    // --- MÉTODOS PARA CONECTAR A TUS BOTONES DE APUESTA ---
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
        // Si no se ha elegido ninguna apuesta, regresa el botón Iniciar a blanco y no arranca
        if (apuestaJugador == -1)
        {
            if (btnIniciar != null)
                btnIniciar.Deseleccionar();
            return;
        }
        if (partidoEnCurso) return;

        partidoEnCurso = true;
        golesAzul = 0;
        golesBlanco = 0;
        indiceVideoActual = 0;

        panelApuestas.SetActive(false);
        panelMarcador.SetActive(true);
        ActualizarTextoMarcador();

        // Detiene la música de fondo al iniciar el partido
        if (musicaFondo != null)
            musicaFondo.Stop();

        // Reproduce el sonido de inicio de partido
        if (audioSource != null && sonidoInicioPartido != null)
            audioSource.PlayOneShot(sonidoInicioPartido);

        // Arranca el primer video que ya estaba precargado
        videoPlayer.Play();
    }

    void AlTerminarVideo(VideoPlayer vp)
    {
        if (!partidoEnCurso) return;

        // Sumar gol si el video que acaba de terminar fue gol (0 = AzulGol, 1 = BlancoGol)
        int tipoVideo = secuenciaOculta[indiceVideoActual];
        if (tipoVideo == 0) golesAzul++;
        else if (tipoVideo == 1) golesBlanco++;
        ActualizarTextoMarcador();

        indiceVideoActual++;

        if (indiceVideoActual < secuenciaOculta.Count)
        {
            // Reproducir inmediatamente el siguiente video de la secuencia
            videoPlayer.clip = estadioElegido.videos[secuenciaOculta[indiceVideoActual]];
            videoPlayer.Play();
        }
        else
        {
            // Se acabaron los 6 videos: pausa el último video y muestra el final
            partidoEnCurso = false;
            videoPlayer.Pause();
            StartCoroutine(SecuenciaFinDePartido());
        }
    }

    void ActualizarTextoMarcador()
    {
        if (txtMarcador != null)
            txtMarcador.text = $"<color=#38B6FF>{golesAzul}</color> - <color=#FFFFFF>{golesBlanco}</color>";
    }

    IEnumerator SecuenciaFinDePartido()
    {
        // 1. Silbato final y mostrar "FIN DE PARTIDO"
        if (audioSource != null && sonidoSilbatoFinal != null)
            audioSource.PlayOneShot(sonidoSilbatoFinal);

        if (panelFinPartido != null)
            panelFinPartido.SetActive(true);

        // Tiempo que se queda visible "FIN DE PARTIDO" antes de cambiar al resultado
        yield return new WaitForSeconds(2.0f);

        // 2. Ocultar el marcador y el panel de Fin de Partido
        if (panelMarcador != null)
            panelMarcador.SetActive(false);

        if (panelFinPartido != null)
            panelFinPartido.SetActive(false);

        // Calcular quién ganó realmente (0 = Azul, 1 = Empate, 2 = Blanco)
        int resultadoReal = 1; // Por defecto empate
        if (golesAzul > golesBlanco)
            resultadoReal = 0;
        else if (golesBlanco > golesAzul)
            resultadoReal = 2;

        // Actualizar el texto según si atinó o no a la apuesta
        if (txtResultadoApuesta != null)
        {
            if (apuestaJugador == resultadoReal)
            {
                txtResultadoApuesta.text = "¡Sí acertaste!";
            }
            else
            {
                txtResultadoApuesta.text = "No acertaste";
            }
        }

        // 3. Reanudar música de fondo y bajar suavemente el Panel de Resultado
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

        // 4. Activar los podios (si ya los tienes arrastrados en el Inspector)
        foreach (GameObject podio in podios)
        {
            if (podio != null)
                podio.SetActive(true);
        }
    }

    // --- MÉTODOS PARA LOS BOTONES DEL PANEL DE RESULTADO ---
    public void VolverAlMenu()
    {
        SceneManager.LoadScene(nombreEscenaMenu);
    }

    public void ReiniciarEscena()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}