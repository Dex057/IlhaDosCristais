using UnityEngine;
using UnityEngine.InputSystem;

// Câmera em terceira pessoa: segue o jogador e gira com o mouse.
public class CameraSeguir : MonoBehaviour
{
    [SerializeField] private Transform alvo;
    [SerializeField] private float distancia = 5f;
    [SerializeField] private float alturaDoFoco = 1.5f;
    [SerializeField] private float sensibilidade = 0.15f;
    [SerializeField] private float anguloMinimo = -20f;
    [SerializeField] private float anguloMaximo = 70f;

    private InputAction acaoOlhar;
    private float giroHorizontal;
    private float giroVertical = 15f;

    private void Awake()
    {
        acaoOlhar = InputSystem.actions.FindAction("Player/Look", throwIfNotFound: true);
        acaoOlhar.Enable();

        giroHorizontal = alvo.eulerAngles.y;

        // Esconde e prende o mouse no centro da tela.
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // LateUpdate roda DEPOIS do Update: assim o jogador já se moveu neste quadro.
    private void LateUpdate()
    {
        // 1. Ler o mouse e acumular os ângulos (só quando o mouse está preso ao jogo).
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 olhar = acaoOlhar.ReadValue<Vector2>();
            giroHorizontal += olhar.x * sensibilidade;
            giroVertical -= olhar.y * sensibilidade;
            giroVertical = Mathf.Clamp(giroVertical, anguloMinimo, anguloMaximo);
        }

        // 2. Calcular onde a câmera deve ficar: atrás do jogador, a uma certa distância.
        Quaternion rotacao = Quaternion.Euler(giroVertical, giroHorizontal, 0f);
        Vector3 foco = alvo.position + Vector3.up * alturaDoFoco;
        Vector3 posicao = foco - rotacao * Vector3.forward * distancia;

        // 3. Não deixa a câmera entrar no chão (morros).
        // Antes era um Linecast: no meio da floresta ele batia nos troncos e a câmera
        // pulava pra dentro da cabeça do jogador (parecia 1ª pessoa ao correr).
        // ponytail: só checa a altura do terreno na posição da câmera; se um morro ficar ENTRE
        // câmera e jogador, voltar a usar Linecast só contra o relevo (amostrando SampleHeight na linha).
        Terrain terreno = Terrain.activeTerrain;
        if (terreno != null)
        {
            float chao = terreno.SampleHeight(posicao) + terreno.transform.position.y + 0.3f;
            posicao.y = Mathf.Max(posicao.y, chao);
        }

        transform.SetPositionAndRotation(posicao, rotacao);
    }
}
