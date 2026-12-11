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

    // Opcional: recorde de tempo, guardado no computador (PlayerPrefs) mesmo depois de fechar o jogo.
    private const string ChaveRecorde = "recorde";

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
            textoVitoria.text = $"Você encontrou todos os cristais!\nTempo: {FormatarTempo(tempo)}\n{TextoRecorde()}\n\nAperte R para jogar de novo";
        }
    }

    // Compara o tempo desta partida com o melhor tempo salvo e atualiza o recorde se for menor.
    private string TextoRecorde()
    {
        float recorde = PlayerPrefs.GetFloat(ChaveRecorde, float.MaxValue);
        bool novoRecorde = tempo < recorde;

        if (novoRecorde)
        {
            recorde = tempo;
            PlayerPrefs.SetFloat(ChaveRecorde, recorde);
            PlayerPrefs.Save();
        }

        return novoRecorde
            ? $"Recorde: {FormatarTempo(recorde)} (Novo recorde!)"
            : $"Recorde: {FormatarTempo(recorde)}";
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
