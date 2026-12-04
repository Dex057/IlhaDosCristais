using System;
using UnityEngine;

// Item coletável. É a "Coin" do jogo 2D, agora em 3D: gira, flutua e some ao ser tocado.
[RequireComponent(typeof(Collider))]
public class Cristal : MonoBehaviour
{
    public event Action Coletado;

    [SerializeField] private float velocidadeGiro = 90f;
    [SerializeField] private float alturaFlutuar = 0.25f;
    [SerializeField] private float velocidadeFlutuar = 2f;
    [SerializeField] private AudioClip somColeta;

    private Vector3 posicaoInicial;
    private bool foiColetado;

    private void Start()
    {
        posicaoInicial = transform.position;
    }

    private void Update()
    {
        // Gira em volta do eixo vertical do mundo.
        transform.Rotate(Vector3.up, velocidadeGiro * Time.deltaTime, Space.World);

        // Sobe e desce suavemente (função seno).
        float deslocamento = Mathf.Sin(Time.time * velocidadeFlutuar) * alturaFlutuar;
        transform.position = posicaoInicial + Vector3.up * deslocamento;
    }

    private void OnTriggerEnter(Collider outro)
    {
        if (foiColetado || !outro.TryGetComponent<PlayerController>(out _))
        {
            return;
        }

        foiColetado = true;

        if (somColeta != null)
        {
            AudioSource.PlayClipAtPoint(somColeta, transform.position);
        }

        Coletado?.Invoke();
        Destroy(gameObject);
    }
}
