using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Controla o placar, o cronômetro e a vitória. Igual ao jogo 2D, com um cronômetro a mais.
public class GameManager : MonoBehaviour
{
    [SerializeField] private TMP_Text textoPontos;
    [SerializeField] private TMP_Text textoTempo;
    [SerializeField] private GameObject painelVitoria;
    [SerializeField] private TMP_Text textoVitoria;

    private int pontos;
    private int totalCristais;
    private float tempo;
    private bool venceu;

    private void Awake()
    {
        Cristal[] cristais = FindObjectsByType<Cristal>(FindObjectsSortMode.None);
        totalCristais = cristais.Length;

        foreach (Cristal cristal in cristais)
        {
            cristal.Coletado += OnCristalColetado;
        }

        painelVitoria.SetActive(false);
        AtualizarTextoPontos();
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        Mouse mouse = Mouse.current;

        // Esc: a primeira vez solta o mouse; com o mouse já solto, sai do jogo.
        if (teclado != null && teclado.escapeKey.wasPressedThisFrame)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                SairDoJogo();
            }
        }

        // Clicar dentro do jogo prende o mouse de novo.
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (venceu)
        {
            // Depois de vencer, R recomeça a fase.
            if (teclado != null && teclado.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        tempo += Time.deltaTime;
        textoTempo.text = $"Tempo: {FormatarTempo(tempo)}";
    }

    private void OnCristalColetado()
    {
        pontos++;
        AtualizarTextoPontos();

        if (pontos == totalCristais)
        {
            venceu = true;
            painelVitoria.SetActive(true);
            textoVitoria.text = $"Você encontrou todos os cristais!\nTempo: {FormatarTempo(tempo)}\n\nAperte R para jogar de novo";
        }
    }

    private void AtualizarTextoPontos()
    {
        textoPontos.text = $"Cristais: {pontos}/{totalCristais}";
    }

    // Transforma segundos em "mm:ss". Ex.: 75 -> "01:15".
    private string FormatarTempo(float segundos)
    {
        int minutos = (int)(segundos / 60);
        int resto = (int)(segundos % 60);
        return $"{minutos:00}:{resto:00}";
    }

    private void SairDoJogo()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
