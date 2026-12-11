using UnityEngine;
using UnityEngine.InputSystem;

// Câmera em terceira pessoa: segue o jogador e gira com o mouse.
public class CameraSeguir : MonoBehaviour
{
    [SerializeField] private Transform alvo;
    [SerializeField] private float distancia = 5f;
    [SerializeField] private float distanciaMinima = 1.5f;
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

        // 3. Não deixa o relevo (morros) ficar entre o jogador e a câmera.
        // Um Linecast contra tudo batia nos troncos das árvores e a câmera pulava para dentro
        // da cabeça do jogador. Por isso só olhamos o terreno: andamos pela linha foco -> câmera
        // e, se o chão passar da altura da linha, paramos a câmera antes (nunca perto demais).
        Terrain terreno = Terrain.activeTerrain;
        if (terreno != null)
        {
            const int passos = 16;
            const float folga = 0.3f;
            float minimo = Mathf.Min(distanciaMinima, distancia);
            Vector3 fim = posicao;
            for (int i = 1; i <= passos; i++)
            {
                Vector3 ponto = Vector3.Lerp(foco, fim, i / (float)passos);
                if (ponto.y < AlturaDoTerreno(terreno, ponto) + folga)
                {
                    float fracao = Mathf.Max((i - 1) / (float)passos, minimo / distancia);
                    posicao = Vector3.Lerp(foco, fim, fracao);
                    break;
                }
            }

            // Mesmo assim a câmera nunca fica abaixo do chão onde está.
            posicao.y = Mathf.Max(posicao.y, AlturaDoTerreno(terreno, posicao) + folga);
        }

        transform.SetPositionAndRotation(posicao, rotacao);
    }

    private static float AlturaDoTerreno(Terrain terreno, Vector3 ponto)
    {
        return terreno.SampleHeight(ponto) + terreno.transform.position.y;
    }
}
