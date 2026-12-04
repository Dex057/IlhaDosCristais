using UnityEngine;
using UnityEngine.InputSystem;

// Mostra quantos quadros por segundo (FPS) o jogo está rodando. Aperte F1 para mostrar/esconder.
// Use para descobrir se o seu jogo está pesado demais para o computador.
public class ContadorFPS : MonoBehaviour
{
    [SerializeField] private bool mostrar = false;

    private float tempoAcumulado;
    private int quadros;
    private float fps;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            mostrar = !mostrar;
        }

        // Conta quantos quadros passaram em meio segundo.
        tempoAcumulado += Time.unscaledDeltaTime;
        quadros++;
        if (tempoAcumulado >= 0.5f)
        {
            fps = quadros / tempoAcumulado;
            tempoAcumulado = 0f;
            quadros = 0;
        }
    }

    private void OnGUI()
    {
        if (mostrar)
        {
            GUI.Label(new Rect(20, Screen.height - 40, 200, 30), $"FPS: {fps:0}");
        }
    }
}
