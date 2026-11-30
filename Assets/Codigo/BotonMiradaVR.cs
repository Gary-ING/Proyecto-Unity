using UnityEngine;
using UnityEngine.UI;

public class BotonMiradaVR : MonoBehaviour
{
    [Header("Configuración de Tiempo")]
    public float tiempoCarga = 3.0f; // 3 segundos para seleccionar

    [Header("Referencias Visuales")]
    public Image imagenFondoBoton;   // La imagen blanca principal del botón
    public Image imagenBarraCarga;   // La imagen gris que se llena de izquierda a derecha

    [Header("Colores")]
    public Color colorNormal = Color.white;
    public Color colorSeleccionado = new Color(0.55f, 0.85f, 1f, 1f); // Azul clarito

    private Button boton;
    private bool estaMirando = false;
    private float temporizador = 0f;
    private bool yaActivado = false;

    void Start()
    {
        boton = GetComponent<Button>();

        if (imagenFondoBoton != null)
            imagenFondoBoton.color = colorNormal;

        if (imagenBarraCarga != null)
            imagenBarraCarga.fillAmount = 0f; // Empieza vacía
    }

    void Update()
    {
        if (estaMirando && !yaActivado)
        {
            temporizador += Time.deltaTime;

            // Llena la barra gris de 0 a 1 (izquierda a derecha)
            if (imagenBarraCarga != null)
                imagenBarraCarga.fillAmount = temporizador / tiempoCarga;

            // Al llegar a los 3 segundos
            if (temporizador >= tiempoCarga)
            {
                yaActivado = true;
                if (imagenBarraCarga != null)
                    imagenBarraCarga.fillAmount = 0f; // Limpia la barra gris

                if (imagenFondoBoton != null)
                    imagenFondoBoton.color = colorSeleccionado; // Pasa a azul clarito

                // Ejecuta lo que tengas conectado en el OnClick() del botón
                if (boton != null)
                    boton.onClick.Invoke();
            }
        }
    }

    // Google Cardboard llama automáticamente a estos dos métodos al mirar/dejar de mirar
    public void OnPointerEnter()
    {
        estaMirando = true;
        temporizador = 0f;
    }

    public void OnPointerExit()
    {
        estaMirando = false;
        temporizador = 0f;
        yaActivado = false; // Permite volver a presionarlo si quitas la mirada y regresas

        if (imagenBarraCarga != null)
            imagenBarraCarga.fillAmount = 0f;
    }
    public void Deseleccionar()
    {
        yaActivado = false;
        temporizador = 0f;

        if (imagenFondoBoton != null)
            imagenFondoBoton.color = colorNormal;

        if (imagenBarraCarga != null)
            imagenBarraCarga.fillAmount = 0f;
    }
}