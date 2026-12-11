using UnityEngine;
using UnityEngine.InputSystem;

// Movimenta o personagem em 3D: andar, correr (Shift), pular (Espaço).
// O movimento é relativo à câmera: "frente" é para onde a câmera está olhando.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimento")]
    [SerializeField] private float velocidadeAndar = 2f;
    [SerializeField] private float velocidadeCorrer = 5.3f;
    [SerializeField] private float velocidadeGiro = 10f;

    [Header("Pulo e gravidade")]
    [SerializeField] private float alturaPulo = 1.2f;
    [SerializeField] private float gravidade = -15f;

    [Header("Queda (entrar no mar fundo ou cair do mapa)")]
    [SerializeField] private float alturaMinima = -1.5f;

    [Header("Sons de passos (opcional)")]
    [SerializeField] private AudioClip[] sonsPassos;
    [SerializeField] private AudioClip somAterrissar;
    [SerializeField] private float volumeSons = 0.5f;

    private CharacterController controle;
    private Animator animador;
    private Transform cameraPrincipal;

    private InputAction acaoMover;
    private InputAction acaoPular;
    private InputAction acaoCorrer;

    private float velocidadeVertical;
    private Vector3 posicaoInicial;

    private void Awake()
    {
        controle = GetComponent<CharacterController>();
        // O padrão (0,001 m) ignora movimentos minúsculos: com FPS muito alto o personagem
        // deixaria de andar e de detectar o chão. Com 0 ele anda igual em qualquer FPS.
        controle.minMoveDistance = 0f;
        animador = GetComponent<Animator>();
        cameraPrincipal = Camera.main.transform;
        posicaoInicial = transform.position;

        // As mesmas ações do jogo 2D (arquivo InputSystem_Actions).
        acaoMover = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        acaoPular = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
        acaoCorrer = InputSystem.actions.FindAction("Player/Sprint", throwIfNotFound: true);
        acaoMover.Enable();
        acaoPular.Enable();
        acaoCorrer.Enable();
    }

    private void Update()
    {
        // 1. Ler o teclado (WASD / setas) e transformar em direção no mundo 3D.
        Vector2 entrada = acaoMover.ReadValue<Vector2>();

        Vector3 frente = cameraPrincipal.forward;
        Vector3 direita = cameraPrincipal.right;
        frente.y = 0f;
        direita.y = 0f;
        frente.Normalize();
        direita.Normalize();

        Vector3 direcao = frente * entrada.y + direita * entrada.x;
        direcao = Vector3.ClampMagnitude(direcao, 1f);

        // 2. Andar ou correr.
        float velocidade = acaoCorrer.IsPressed() ? velocidadeCorrer : velocidadeAndar;

        // 3. Virar o personagem para onde ele está andando.
        if (direcao.sqrMagnitude > 0.01f)
        {
            Quaternion rotacaoAlvo = Quaternion.LookRotation(direcao);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacaoAlvo, velocidadeGiro * Time.deltaTime);
        }

        // 4. Gravidade e pulo.
        bool noChao = controle.isGrounded;
        if (noChao && velocidadeVertical < 0f)
        {
            velocidadeVertical = -2f; // mantém o personagem "grudado" no chão
        }

        bool pulou = false;
        if (noChao && acaoPular.WasPressedThisFrame())
        {
            // Fórmula da física: velocidade necessária para alcançar a altura desejada.
            velocidadeVertical = Mathf.Sqrt(alturaPulo * -2f * gravidade);
            pulou = true;
        }

        velocidadeVertical += gravidade * Time.deltaTime;

        // 5. Mover de verdade.
        Vector3 movimento = direcao * velocidade + Vector3.up * velocidadeVertical;
        controle.Move(movimento * Time.deltaTime);

        // 6. Se caiu do mapa, volta para o início.
        if (transform.position.y < alturaMinima)
        {
            VoltarAoInicio();
        }

        AtualizarAnimacao(direcao.magnitude * velocidade, noChao, pulou);
    }

    private void AtualizarAnimacao(float velocidadeAtual, bool noChao, bool pulou)
    {
        if (animador == null)
        {
            return;
        }

        // Nomes dos parâmetros do Animator "StarterAssetsThirdPerson".
        animador.SetFloat("Speed", velocidadeAtual, 0.1f, Time.deltaTime);
        animador.SetFloat("MotionSpeed", 1f);
        animador.SetBool("Grounded", noChao);
        animador.SetBool("Jump", pulou);
        animador.SetBool("FreeFall", !noChao && velocidadeVertical < -3f);
    }

    private void VoltarAoInicio()
    {
        // O CharacterController precisa ser desligado para podermos "teletransportar".
        controle.enabled = false;
        transform.position = posicaoInicial;
        velocidadeVertical = 0f;
        controle.enabled = true;
    }

    // As animações do personagem chamam estes métodos (Animation Events).
    // Mesmo sem sons, eles precisam existir para não aparecer erro no Console.
    private void OnFootstep(AnimationEvent evento)
    {
        if (evento.animatorClipInfo.weight > 0.5f && sonsPassos != null && sonsPassos.Length > 0)
        {
            AudioClip som = sonsPassos[Random.Range(0, sonsPassos.Length)];
            AudioSource.PlayClipAtPoint(som, transform.position, volumeSons);
        }
    }

    private void OnLand(AnimationEvent evento)
    {
        if (evento.animatorClipInfo.weight > 0.5f && somAterrissar != null)
        {
            AudioSource.PlayClipAtPoint(somAterrissar, transform.position, volumeSons);
        }
    }
}
