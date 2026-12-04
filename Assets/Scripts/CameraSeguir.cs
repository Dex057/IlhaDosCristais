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

        // 3. Se tiver um morro ou árvore no caminho, aproxima a câmera.
        if (Physics.Linecast(foco, posicao, out RaycastHit colisao, ~0, QueryTriggerInteraction.Ignore))
        {
            posicao = colisao.point + colisao.normal * 0.2f;
        }

        transform.SetPositionAndRotation(posicao, rotacao);
    }
}
