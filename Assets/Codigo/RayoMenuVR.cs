using UnityEngine;

public class RayoMenuVR : MonoBehaviour
{
    public float distanciaMaxima = 1000f;
    public LayerMask capaInteractiva;

    private BotonMenuVR botonActual = null;

    void Update()
    {
        Ray rayo = new Ray(transform.position, transform.forward);
        RaycastHit golpe;

        if (Physics.Raycast(rayo, out golpe, distanciaMaxima, capaInteractiva))
        {
            BotonMenuVR boton = golpe.collider.GetComponent<BotonMenuVR>();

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