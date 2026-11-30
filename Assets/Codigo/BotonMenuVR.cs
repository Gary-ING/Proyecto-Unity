using UnityEngine;
using UnityEngine.UI;

public class BotonMenuVR : MonoBehaviour
{
    [Header("Configuración de Carga")]
    public float tiempoCarga = 2.0f;
    public Image imagenCargaColor2; // La segunda imagen (en modo Filled)

    private float temporizador = 0f;
    private bool mirando = false;
    private bool yaActivado = false;
    private Button boton;

    void Awake()
    {
        boton = GetComponent<Button>();
    }

    void OnEnable()
    {
        ReiniciarBoton();
    }

    void Update()
    {
        if (mirando && !yaActivado)
        {
            temporizador += Time.deltaTime;

            if (imagenCargaColor2 != null)
                imagenCargaColor2.fillAmount = temporizador / tiempoCarga;

            if (temporizador >= tiempoCarga)
            {
                yaActivado = true;
                if (boton != null)
                    boton.onClick.Invoke();
            }
        }
    }

    public void OnPointerEnter()
    {
        mirando = true;
    }

    public void OnPointerExit()
    {
        ReiniciarBoton();
    }

    public void ReiniciarBoton()
    {
        mirando = false;
        yaActivado = false;
        temporizador = 0f;

        if (imagenCargaColor2 != null)
            imagenCargaColor2.fillAmount = 0f;
    }
}