using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Teste automatico em Play Mode: tira fotos, pega todos os cristais e confere a vitoria.
public static class IlhaTeste
{
    static int quadro, passo = -1;
    static float alvoT;
    static Transform[] cristais;
    static string dir;

    public static void Rodar()
    {
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-shotDir=")) dir = a.Substring(9);
        SessionState.SetString("IlhaDir", dir ?? "Capturas");
        SessionState.SetBool("IlhaTeste", true);
        EditorSceneManager.OpenScene("Assets/Scenes/Ilha.unity");
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Registrar()
    {
        if (!SessionState.GetBool("IlhaTeste", false) || !EditorApplication.isPlayingOrWillChangePlaymode) return;
        dir = SessionState.GetString("IlhaDir", "Capturas");
        Directory.CreateDirectory(dir);
        EditorApplication.update += Tick;
    }

    static void Foto(string nome)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        File.WriteAllBytes(dir + "/" + nome + ".png", t.EncodeToPNG());
        RenderTexture.active = null;
    }

    static void Teleportar(Vector3 p)
    {
        var j = GameObject.Find("Jogador");
        var cc = j.GetComponent<CharacterController>();
        cc.enabled = false; j.transform.position = p; cc.enabled = true;
    }

    static void Tick()
    {
        if (!Application.isPlaying) return;
        quadro++;
        if (quadro < 30 || Time.time < 2f) return;
        if (Time.time < alvoT) return;

        if (passo == -1)
        {
            var pai = GameObject.Find("Cristais").transform;
            cristais = new Transform[pai.childCount];
            for (int i = 0; i < cristais.Length; i++) cristais[i] = pai.GetChild(i);
            var te = Terrain.activeTerrain;
            Debug.Log("[Teste] terreno dist=" + te.detailObjectDistance + " dens=" + te.detailObjectDensity + " folhagem=" + te.drawTreesAndFoliage + " protos=" + te.terrainData.detailPrototypes.Length + " scatter=" + te.terrainData.detailScatterMode + " instancing=" + te.drawInstanced);
            Foto("play_inicio");
            Debug.Log("[Teste] cristais=" + cristais.Length + " | " + GameObject.Find("TextoPontos").GetComponent<TMP_Text>().text);
            passo = 0;
            // primeiro vai a um cristal do interior para ver a grama
            Teleportar(cristais[5].position + new Vector3(0, 0.5f, 0)); alvoT = Time.time + 0.2f;
            return;
        }
        if (passo == 0)
        {
            // desloca o jogador um pouco para a camera olhar a grama sem coletar o cristal
            passo = 1; alvoT = Time.time + 4f; return;
        }
        if (passo == 1) { Foto("play_grama"); passo = 2; return; }

        int i2 = passo - 2;
        if (i2 < cristais.Length)
        {
            if (cristais[i2] != null) Teleportar(cristais[i2].position);
            passo++; alvoT = Time.time + 0.7f; return;
        }
        var pontos = GameObject.Find("TextoPontos").GetComponent<TMP_Text>().text;
        var painel = GameObject.Find("Interface").transform.Find("PainelVitoria").gameObject.activeSelf;
        var vit = GameObject.Find("Interface").GetComponentInChildren<TMP_Text>(true);
        var textoVit = GameObject.Find("Interface").transform.Find("PainelVitoria/TextoVitoria").GetComponent<TMP_Text>().text;
        Debug.Log("[Teste] FINAL placar='" + pontos + "' painelVitoria=" + painel + " texto='" + textoVit.Replace("\n", " | ") + "'");
        EditorApplication.Exit(painel ? 0 : 2);
    }
}
