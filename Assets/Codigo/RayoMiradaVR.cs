using UnityEngine;

public class RayoMiradaVR : MonoBehaviour
{
    public float distanciaMaxima = 1000f;
    public LayerMask capaInteractiva;

    private BotonMiradaVR botonActual = null;

    void Update()
    {
        Ray rayo = new Ray(transform.position, transform.forward);
        RaycastHit golpe;

        if (Physics.Raycast(rayo, out golpe, distanciaMaxima, capaInteractiva))
        {
            BotonMiradaVR boton = golpe.collider.GetComponent<BotonMiradaVR>();

            if (boton != botonActual)
            {
                if (botonActual != null)
                    botonActual.OnPointerExit();

                botonActual = boton;

                if (botonActual != null)
                    botonActual.OnPointerEnter();
            }
        }
        else
        {
            if (botonActual != null)
            {
                botonActual.OnPointerExit();
                botonActual = null;
            }
        }
    }
}