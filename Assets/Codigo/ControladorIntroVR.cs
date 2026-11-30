using System.Collections;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

public class ControladorIntroVR : MonoBehaviour
{
    [Header("Configuración de Videos")]
    public VideoPlayer videoPlayer;
    [Tooltip("Elemento 0: Intro UEFA | Elemento 1: Tutorial")]
    public VideoClip[] videos;
    public float tiempoEsperaInicial = 1.0f; // Segundos en pausa antes de arrancar el primer video

    [Header("Siguiente Escena")]
    public string nombreEscenaJuego = "PruebaEscenarioVideosRandom";

    private int indiceActual = 0;
    private bool cambiandoEscena = false;
    private float tiempoUltimoSkip = -1f;
    private Coroutine corrutinaEspera;

    void Start()
    {
        if (videoPlayer == null || videos == null || videos.Length == 0)
        {
            IrAlJuego();
            return;
        }

        videoPlayer.isLooping = false;
        videoPlayer.loopPointReached += AlTerminarVideo;
        videoPlayer.prepareCompleted += AlEstarListo;

        ReproducirVideoActual();
    }

    void ReproducirVideoActual()
    {
        if (indiceActual >= videos.Length || videos[indiceActual] == null)
        {
            IrAlJuego();
            return;
        }

        videoPlayer.Stop();
        videoPlayer.clip = videos[indiceActual];
        videoPlayer.Prepare();
    }

    void AlEstarListo(VideoPlayer vp)
    {
        if (cambiandoEscena) return;

        // Solo aplica la pausa de 1 segundo al primer video (justo al cargar la escena)
        if (indiceActual == 0 && tiempoEsperaInicial > 0f)
        {
            if (corrutinaEspera != null) StopCoroutine(corrutinaEspera);
            corrutinaEspera = StartCoroutine(EsperarYReproducir(vp));
        }
        else
        {
            vp.Play();
        }
    }

    IEnumerator EsperarYReproducir(VideoPlayer vp)
    {
        vp.Pause(); // Se queda pausado mientras termina de estabilizarse la escena
        yield return new WaitForSeconds(tiempoEsperaInicial);

        if (!cambiandoEscena && indiceActual == 0)
        {
            vp.Play();
        }
    }

    void AlTerminarVideo(VideoPlayer vp)
    {
        AvanzarSiguiente();
    }

    // Conecta esta función al On Click () de tu botón Skip
    public void BotonSkip()
    {
        if (Time.time - tiempoUltimoSkip < 0.8f) return;
        tiempoUltimoSkip = Time.time;

        AvanzarSiguiente();
    }

    void AvanzarSiguiente()
    {
        if (cambiandoEscena) return;

        // Cancela la espera si el usuario dio Skip antes de que pasara el segundo
        if (corrutinaEspera != null)
        {
            StopCoroutine(corrutinaEspera);
            corrutinaEspera = null;
        }

        indiceActual++;
        if (indiceActual < videos.Length && videos[indiceActual] != null)
        {
            ReproducirVideoActual();
        }
        else
        {
            IrAlJuego();
        }
    }

    void IrAlJuego()
    {
        if (cambiandoEscena) return;
        cambiandoEscena = true;

        if (corrutinaEspera != null) StopCoroutine(corrutinaEspera);
        if (videoPlayer != null) videoPlayer.Stop();

        SceneManager.LoadScene(nombreEscenaJuego);
    }
}