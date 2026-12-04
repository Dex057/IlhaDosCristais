using UnityEngine;

// Animação simples do boneco do jogador (braços e pernas balançam conforme a velocidade).
// Substitui o Animator do pacote Starter Assets, que não está neste projeto.
public class BonecoAnimado : MonoBehaviour
{
    [SerializeField] private Transform bracoEsquerdo;
    [SerializeField] private Transform bracoDireito;
    [SerializeField] private Transform pernaEsquerda;
    [SerializeField] private Transform pernaDireita;
    [SerializeField] private float amplitude = 50f;

    private CharacterController controle;
    private float fase;
    private float tempoNoAr;

    private void Awake()
    {
        controle = GetComponent<CharacterController>();
    }

    private void Update()
    {
        Vector3 v = controle.velocity;
        v.y = 0f;
        float velocidade = v.magnitude;
        // isGrounded oscila entre quadros; só vale como "no ar" depois de um instante.
        tempoNoAr = controle.isGrounded ? 0f : tempoNoAr + Time.deltaTime;
        bool noChao = tempoNoAr < 0.12f;

        // Quanto mais rápido, mais rápido e mais largo o balanço.
        fase += velocidade * 2.2f * Time.deltaTime;
        float forca = Mathf.Clamp01(velocidade / 5f);
        float balanco = Mathf.Sin(fase) * amplitude * Mathf.Lerp(0.4f, 1f, forca) * (velocidade > 0.1f ? 1f : 0f);

        if (!noChao)
        {
            // No ar: braços para cima, pernas separadas.
            bracoEsquerdo.localRotation = Quaternion.Euler(-150f, 0f, 0f);
            bracoDireito.localRotation = Quaternion.Euler(-150f, 0f, 0f);
            pernaEsquerda.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            pernaDireita.localRotation = Quaternion.Euler(20f, 0f, 0f);
            return;
        }

        bracoEsquerdo.localRotation = Quaternion.Euler(balanco, 0f, 0f);
        bracoDireito.localRotation = Quaternion.Euler(-balanco, 0f, 0f);
        pernaEsquerda.localRotation = Quaternion.Euler(-balanco, 0f, 0f);
        pernaDireita.localRotation = Quaternion.Euler(balanco, 0f, 0f);
    }
}
