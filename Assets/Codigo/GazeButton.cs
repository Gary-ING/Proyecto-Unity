using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public class GazeButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public float dwellTime = 1.5f;
    public UnityEvent onGazeComplete;
    public AudioSource audioSource;
    public AudioClip sonidoClicLego;
    private float timer;
    private bool isGazing;

    public void OnPointerEnter(PointerEventData eventData)
    {
        isGazing = true;
        timer = 0f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isGazing = false;
        timer = 0f;
    }

    void Update()
    {
        if (isGazing)
        {
            timer += Time.deltaTime;
            if (timer >= dwellTime)
            {
                isGazing = false;
                if (audioSource && sonidoClicLego)
                    audioSource.PlayOneShot(sonidoClicLego);
                onGazeComplete?.Invoke();
            }
        }
    }
}
