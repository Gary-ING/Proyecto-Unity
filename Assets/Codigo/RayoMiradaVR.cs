using UnityEngine;

public class RayoMiradaVR : MonoBehaviour
{
    public float distanciaMaxima = 1000f;
    public LayerMask capaInteractiva;

    public BotonMiradaVR BotonActual { get; private set; } = null;

    void Update()
    {
        Ray rayo = new Ray(transform.position, transform.forward);
        RaycastHit golpe;

        if (Physics.Raycast(rayo, out golpe, distanciaMaxima, capaInteractiva))
        {
            BotonMiradaVR boton = golpe.collider.GetComponent<BotonMiradaVR>();

            if (boton != BotonActual)
            {
                if (BotonActual != null)
                    BotonActual.OnPointerExit();

                BotonActual = boton;

                if (BotonActual != null)
                    BotonActual.OnPointerEnter();
            }
        }
        else
        {
            if (BotonActual != null)
            {
                BotonActual.OnPointerExit();
                BotonActual = null;
            }
        }
    }
}