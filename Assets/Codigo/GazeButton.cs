using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class GazeButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Configuración de Mirada")]
    public float tiempoCarga = 1.5f; // Segundos mirando el botón para activarlo
    public Image imagenBarraCarga;   // La imagen que se llenará de izquierda a derecha

    [Header("Acción al completarse")]
    public UnityEvent alCompletarMirada;

    private float temporizador = 0f;
    private bool mirando = false;
    private bool yaActivado = false;

    void Start()
    {
        if (imagenBarraCarga != null)
        {
            imagenBarraCarga.type = Image.Type.Filled;
            imagenBarraCarga.fillMethod = Image.FillMethod.Horizontal;
            imagenBarraCarga.fillOrigin = (int)Image.OriginHorizontal.Left; // Llena hacia la derecha
            imagenBarraCarga.fillAmount = 0f;
        }
    }

    void Update()
    {
        if (mirando && !yaActivado)
        {
            temporizador += Time.deltaTime;

            if (imagenBarraCarga != null)
                imagenBarraCarga.fillAmount = Mathf.Clamp01(temporizador / tiempoCarga);

            if (temporizador >= tiempoCarga)
            {
                yaActivado = true;
                alCompletarMirada.Invoke();
            }
        }
        else if (!mirando && temporizador > 0f)
        {
            // Se vacía suavemente al apartar la mirada
            temporizador = Mathf.Max(0f, temporizador - Time.deltaTime * 2f);
            if (imagenBarraCarga != null)
                imagenBarraCarga.fillAmount = temporizador / tiempoCarga;
        }
    }

    // Se ejecutan automáticamente gracias al Physics Raycaster de tu Main Camera
    public void OnPointerEnter(PointerEventData eventData)
    {
        mirando = true;
        yaActivado = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        mirando = false;
        yaActivado = false;
    }
}