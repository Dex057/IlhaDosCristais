using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// Teste automatico de Play Mode: usa teclado e mouse virtuais para andar, correr, pular, girar a camera,
// cair no mar, coletar os cristais, vencer, recomecar (R), bater o recorde e sair (Esc).
// Uso: Unity -batchmode -projectPath . -executeMethod IlhaTesteJogo.Rodar -logFile - -shotDir=Capturas
public static class IlhaTesteJogo
{
    class Esperar { public float ate; public Esperar(float s) { ate = Time.time + s; } }

    static IEnumerator roteiro;
    static object atual;
    static int quadro;
    static string dir;
    static int falhas, passou;
    static readonly StringBuilder relatorio = new StringBuilder();
    static int erros;
    static bool esperandoSair, iniciou;

    static Keyboard teclado;
    static Mouse mouse;
    static readonly HashSet<Key> presas = new HashSet<Key>();

    public static void Rodar()
    {
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-shotDir=")) dir = a.Substring(9);
        SessionState.SetString("IlhaDirTJ", dir ?? "Capturas");
        SessionState.SetBool("IlhaTesteJogo", true);
        EditorSceneManager.OpenScene("Assets/Scenes/Ilha.unity");
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Registrar()
    {
        if (!SessionState.GetBool("IlhaTesteJogo", false) || !EditorApplication.isPlayingOrWillChangePlaymode) return;
        dir = SessionState.GetString("IlhaDirTJ", "Capturas");
        Directory.CreateDirectory(dir);
        Application.logMessageReceived += (msg, pilha, tipo) =>
        {
            if (pilha != null && pilha.Contains("UnityEditor.Search")) return; // ruido interno do editor
            if (tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Assert)
            {
                erros++;
                relatorio.AppendLine("  [console] " + tipo + ": " + msg);
            }
        };
        EditorApplication.update += Tick;
    }

    // ------------------------------------------------------------ infraestrutura
    static void Tick()
    {
        if (!Application.isPlaying)
        {
            if (iniciou) Terminar();
            return;
        }
        quadro++;
        if (quadro < 30 || Time.time < 2f) return;
        if (roteiro == null) { roteiro = Roteiro(); iniciou = true; }

        if (atual is Esperar e && Time.time < e.ate) return;
        try
        {
            if (!roteiro.MoveNext()) { Terminar(); return; }
            atual = roteiro.Current;
        }
        catch (System.Exception ex)
        {
            Falha("EXCECAO no teste", ex.ToString());
            Terminar();
        }
    }

    static void Terminar()
    {
        EditorApplication.update -= Tick;
        iniciou = false;
        if (esperandoSair) Checar("Esc (mouse solto) fecha o jogo", true, "o Play Mode parou");
        Checar("Console sem erros", erros == 0, erros + " erro(s)");
        Debug.Log("[Teste] ===== RESULTADO: " + passou + " ok, " + falhas + " falha(s) =====\n" + relatorio);
        File.WriteAllText(dir + "/resultado.txt", relatorio.ToString());
        EditorApplication.Exit(falhas == 0 ? 0 : 1);
    }

    static void Checar(string nome, bool ok, string detalhe = "")
    {
        if (ok) passou++; else falhas++;
        relatorio.AppendLine((ok ? "PASS  " : "FAIL  ") + nome + (detalhe != "" ? "  -> " + detalhe : ""));
    }

    static void Falha(string nome, string detalhe) => Checar(nome, false, detalhe);

    static Esperar Seg(float s) => new Esperar(s);

    // ------------------------------------------------------------ entrada virtual
    static void CriarDispositivos()
    {
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Time.captureFramerate = 60; // 1 quadro = 1/60 s, como num PC normal, e o teste roda rapido
        var aux = new GameObject("TesteAux");
        Object.DontDestroyOnLoad(aux);
        aux.AddComponent<TesteCursorAntes>();
        aux.AddComponent<TesteCursorDepois>();
        TesteCursorAntes.Forcar = true;
        teclado = InputSystem.AddDevice<Keyboard>("TesteTeclado");
        mouse = InputSystem.AddDevice<Mouse>("TesteMouse");
    }

    static void Segurar(params Key[] teclas) { foreach (var k in teclas) presas.Add(k); InputSystem.QueueStateEvent(teclado, new KeyboardState(Lista())); }
    static void Soltar(params Key[] teclas) { foreach (var k in teclas) presas.Remove(k); InputSystem.QueueStateEvent(teclado, new KeyboardState(Lista())); }
    static void SoltarTudo() { presas.Clear(); InputSystem.QueueStateEvent(teclado, new KeyboardState()); }
    static Key[] Lista() { var l = new Key[presas.Count]; presas.CopyTo(l); return l; }
    static void MoverMouse(float dx, float dy) => InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(dx, dy));
    static void Clicar() => InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
    static void SoltarClique() => InputSystem.QueueStateEvent(mouse, new MouseState());

    // ------------------------------------------------------------ ajudantes de cena
    static Transform Jog => GameObject.Find("Jogador").transform;
    static CharacterController CC => Jog.GetComponent<CharacterController>();
    static Transform Cam => Camera.main.transform;
    static Terrain Ter => Terrain.activeTerrain;
    static float Chao(Vector3 p) => Ter.SampleHeight(p) + Ter.transform.position.y;
    static string Texto(string nome) => GameObject.Find(nome).GetComponent<TMP_Text>().text;
    static Vector3 Plano(Vector3 v) { v.y = 0; return v; }

    static void Teleportar(Vector3 p)
    {
        var cc = CC;
        cc.enabled = false; Jog.position = p; cc.enabled = true;
    }

    static float Yaw(Transform t) => t.eulerAngles.y;
    static float DeltaAngulo(float a, float b) => Mathf.DeltaAngle(a, b);

    // Procura um trecho plano da ilha, sem arvores por perto.
    static Vector3 AcharPlano()
    {
        var t = Ter; var td = t.terrainData; var o = t.transform.position;
        var arvores = td.treeInstances;
        Vector3 melhor = Vector3.zero; float melhorNota = float.MaxValue;
        for (float x = -120; x <= 120; x += 4)
            for (float z = -120; z <= 120; z += 4)
            {
                var p = new Vector3(x, 0, z);
                float h = Chao(p);
                if (h < 3f) continue;
                float nota = 0;
                for (int a = 0; a < 8; a++)
                {
                    float ang = a * Mathf.PI / 4;
                    var q = p + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 7f;
                    nota += Mathf.Abs(Chao(q) - h);
                }
                foreach (var ti in arvores)
                {
                    var w = new Vector3(ti.position.x * td.size.x + o.x, 0, ti.position.z * td.size.z + o.z);
                    if ((w - p).sqrMagnitude < 10f * 10f) { nota += 100; break; }
                }
                if (nota < melhorNota) { melhorNota = nota; melhor = new Vector3(x, h + 0.3f, z); }
            }
        return melhor;
    }

    // Procura o ponto da floresta com mais arvores em volta.
    static Vector3 AcharFloresta()
    {
        var t = Ter; var td = t.terrainData; var o = t.transform.position;
        var pos = new List<Vector3>();
        foreach (var ti in td.treeInstances) pos.Add(new Vector3(ti.position.x * td.size.x + o.x, 0, ti.position.z * td.size.z + o.z));
        int melhorN = -1; Vector3 melhor = Vector3.zero;
        for (int i = 0; i < pos.Count; i += 7)
        {
            int n = 0;
            for (int j = 0; j < pos.Count; j++) if ((pos[j] - pos[i]).sqrMagnitude < 8f * 8f) n++;
            if (n > melhorN && Chao(pos[i]) > 3f) { melhorN = n; melhor = pos[i]; }
        }
        // um ponto livre (sem tronco por perto) ao lado da arvore escolhida
        for (int k = 0; k < 200; k++)
        {
            float ang = k * 2.4f, r = 2.5f + (k % 5);
            var c = melhor + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * r;
            bool livre = true;
            foreach (var q in pos) if ((q - c).sqrMagnitude < 1.6f * 1.6f) { livre = false; break; }
            if (livre) { melhor = c; break; }
        }
        melhor.y = Chao(melhor) + 0.5f;
        Debug.Log("[Teste] floresta densa: " + melhorN + " arvores em 8 m, em " + melhor);
        return melhor;
    }

    static void Foto(string nome)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        File.WriteAllBytes(dir + "/" + nome + ".png", tex.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
    }

    // ------------------------------------------------------------ o roteiro
    static IEnumerator Roteiro()
    {
        CriarDispositivos();
        PlayerPrefs.DeleteKey("recorde");
        yield return Seg(0.5f);

        // 1. Nascer no lugar certo
        var inicio = Jog.position;
        yield return Seg(1f);
        float distCam0 = Vector3.Distance(Cam.position, Jog.position + Vector3.up * 1.5f);
        Checar("Nasce no chao e nao cai", CC.isGrounded && Mathf.Abs(Jog.position.y - Chao(Jog.position)) < 0.6f, "y=" + Jog.position.y.ToString("0.00") + " chao=" + Chao(Jog.position).ToString("0.00"));
        Checar("Camera em 3a pessoa (~5 m atras)", distCam0 > 3.5f && distCam0 < 5.3f, "dist=" + distCam0.ToString("0.00"));
        Checar("Placar inicial 0/N", Texto("TextoPontos").StartsWith("Cristais: 0/"), Texto("TextoPontos"));
        Foto("01_inicio");

        // 2. Ir para um trecho plano para medir andar/correr/pular sem arvores
        var plano = AcharPlano();
        Teleportar(plano);
        yield return Seg(1.0f);
        var camFrente = Plano(Cam.forward).normalized; var camDir = Plano(Cam.right).normalized;

        // Andar (W)
        var p0 = Jog.position; Segurar(Key.W); yield return Seg(2f); Soltar(Key.W);
        var d = Plano(Jog.position - p0);
        Checar("Andar (W): ~2 m/s", d.magnitude > 2.8f && d.magnitude < 4.6f, d.magnitude.ToString("0.00") + " m em 2 s");
        Checar("Andar (W): vai para onde a camera olha", Vector3.Dot(d.normalized, camFrente) > 0.9f, "dot=" + Vector3.Dot(d.normalized, camFrente).ToString("0.00"));
        float dAndar = d.magnitude;
        yield return Seg(0.4f);

        // Correr (Shift+W)
        Teleportar(plano); yield return Seg(0.6f);
        p0 = Jog.position; Segurar(Key.W, Key.LeftShift); yield return Seg(2f); SoltarTudo();
        d = Plano(Jog.position - p0);
        Checar("Correr (Shift+W): ~5,3 m/s e mais rapido que andar", d.magnitude > dAndar * 1.8f && d.magnitude < 12.5f, d.magnitude.ToString("0.00") + " m em 2 s (andar=" + dAndar.ToString("0.00") + ")");
        yield return Seg(0.4f);

        // Para tras (S), esquerda (A), direita (D): sao relativos a camera
        Teleportar(plano); yield return Seg(0.6f);
        camFrente = Plano(Cam.forward).normalized; camDir = Plano(Cam.right).normalized;
        p0 = Jog.position; Segurar(Key.S); yield return Seg(0.8f); SoltarTudo(); d = Plano(Jog.position - p0);
        Checar("Tras (S)", Vector3.Dot(d.normalized, -camFrente) > 0.85f && d.magnitude > 0.8f, "dot=" + Vector3.Dot(d.normalized, -camFrente).ToString("0.00") + " dist=" + d.magnitude.ToString("0.00"));
        Teleportar(plano); yield return Seg(0.6f);
        p0 = Jog.position; Segurar(Key.A); yield return Seg(0.8f); SoltarTudo(); d = Plano(Jog.position - p0);
        Checar("Esquerda (A)", Vector3.Dot(d.normalized, -camDir) > 0.85f && d.magnitude > 0.8f, "dot=" + Vector3.Dot(d.normalized, -camDir).ToString("0.00"));
        Teleportar(plano); yield return Seg(0.6f);
        p0 = Jog.position; Segurar(Key.D); yield return Seg(0.8f); SoltarTudo(); d = Plano(Jog.position - p0);
        Checar("Direita (D)", Vector3.Dot(d.normalized, camDir) > 0.85f && d.magnitude > 0.8f, "dot=" + Vector3.Dot(d.normalized, camDir).ToString("0.00"));

        // Personagem vira para onde anda
        Teleportar(plano); yield return Seg(0.6f);
        Segurar(Key.D); yield return Seg(1f); SoltarTudo();
        float angPers = DeltaAngulo(Jog.eulerAngles.y, Quaternion.LookRotation(camDir).eulerAngles.y);
        Checar("Personagem vira para a direcao do movimento", Mathf.Abs(angPers) < 20f, "erro=" + angPers.ToString("0.0") + " graus");

        // Pular (Espaco)
        Teleportar(plano); yield return Seg(1f);
        float y0 = Jog.position.y, pico = y0;
        Segurar(Key.Space); yield return null; Soltar(Key.Space);
        float fim = Time.time + 1.6f;
        while (Time.time < fim) { pico = Mathf.Max(pico, Jog.position.y); yield return null; }
        Checar("Pular (Espaco): ~1,2 m", pico - y0 > 0.8f && pico - y0 < 1.6f, "subiu " + (pico - y0).ToString("0.00") + " m");
        Checar("Volta ao chao depois do pulo", CC.isGrounded, "grounded=" + CC.isGrounded);
        // Nao pula no ar
        Segurar(Key.Space); yield return null; Soltar(Key.Space);
        yield return Seg(0.25f); Segurar(Key.Space); yield return null; Soltar(Key.Space);
        float pico2 = y0; fim = Time.time + 1.6f;
        while (Time.time < fim) { pico2 = Mathf.Max(pico2, Jog.position.y); yield return null; }
        Checar("Nao pula duas vezes no ar", pico2 - y0 < 1.6f, "pico=" + (pico2 - y0).ToString("0.00") + " m");
        Foto("02_plano");

        // 3. Camera: o mouse chega na acao Look; o giro da camera (que o jogo so aplica com o cursor preso, algo que
        //    o editor sem janela nao permite) e movido por reflexao para conferir que o movimento segue a camera.
        yield return Seg(0.5f);
        TesteCursorDepois.LookX = 0;
        for (int i = 0; i < 4; i++) { MoverMouse(60, 0); yield return null; }
        Checar("Mouse X chega na acao Look (direita = positivo)", TesteCursorDepois.LookX > 0f, "maior leitura=" + TesteCursorDepois.LookX.ToString("0.00"));
        float yaw0 = Yaw(Cam);
        GirarCamera(35f); yield return Seg(0.3f);
        float dyaw = DeltaAngulo(yaw0, Yaw(Cam));
        Checar("Camera gira com o giro horizontal", Mathf.Abs(dyaw - 35f) < 2f, "girou " + dyaw.ToString("0.0") + " graus (esperado 35)");
        camFrente = Plano(Cam.forward).normalized;
        Teleportar(plano); yield return Seg(0.5f);
        p0 = Jog.position; Segurar(Key.W); yield return Seg(1f); SoltarTudo(); d = Plano(Jog.position - p0);
        Checar("Depois de girar, W segue a camera", d.magnitude > 1f && Vector3.Dot(d.normalized, camFrente) > 0.85f, "dot=" + Vector3.Dot(d.normalized, camFrente).ToString("0.00"));

        // 4. Camera na floresta: nao pode "colar" no personagem nem entrar no chao
        var floresta = AcharFloresta();
        Teleportar(floresta); yield return Seg(0.8f);
        Foto("03_floresta");
        float minDist = 99f, minAlt = 99f; int quadros = 0;
        Segurar(Key.W, Key.LeftShift);
        fim = Time.time + 7f;
        while (Time.time < fim)
        {
            GirarCamera(0.6f);
            var foco = Jog.position + Vector3.up * 1.5f;
            minDist = Mathf.Min(minDist, Vector3.Distance(Cam.position, foco));
            minAlt = Mathf.Min(minAlt, Cam.position.y - Chao(Cam.position));
            quadros++;
            yield return null;
        }
        SoltarTudo();
        Checar("Floresta: camera nunca cola no personagem (>= 3 m)", minDist >= 3f, "minimo=" + minDist.ToString("0.00") + " m em " + quadros + " quadros");
        Checar("Floresta: camera nunca entra no chao", minAlt >= 0.05f, "altura minima sobre o chao=" + minAlt.ToString("0.00"));
        Foto("04_floresta_correndo");

        // Camera em encosta: de costas para o morro (camera sobe) e de frente (camera desce)
        float minAltEncosta = 99f, minDistEncosta = 99f;
        var topo = AcharPico();
        for (int volta = 0; volta < 8; volta++)
        {
            float ang = volta * 45f * Mathf.Deg2Rad;
            var p = topo + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 22f;
            p.y = Chao(p) + 0.4f;
            Teleportar(p); yield return Seg(0.6f);
            Segurar(Key.W); float f2 = Time.time + 1.2f;
            while (Time.time < f2)
            {
                GirarCamera(0.6f);
                minAltEncosta = Mathf.Min(minAltEncosta, Cam.position.y - Chao(Cam.position));
                minDistEncosta = Mathf.Min(minDistEncosta, Vector3.Distance(Cam.position, Jog.position + Vector3.up * 1.5f));
                yield return null;
            }
            SoltarTudo();
        }
        Checar("Encosta: camera nunca entra no chao", minAltEncosta >= 0.05f, "altura minima=" + minAltEncosta.ToString("0.00"));
        Checar("Encosta: camera nunca dentro da cabeca (>= 1 m)", minDistEncosta >= 1f, "minimo=" + minDistEncosta.ToString("0.00"));

        // 5. Cair no mar volta ao inicio
        var mar = AcharMarFundo();
        Teleportar(mar + Vector3.up * 1f);
        yield return Seg(3f);
        float dIni = Vector3.Distance(Plano(Jog.position), Plano(inicio));
        Checar("Cair no mar fundo => volta ao inicio", dIni < 2f && Jog.position.y > -1.5f, "dist ao inicio=" + dIni.ToString("0.00") + " y=" + Jog.position.y.ToString("0.00"));
        Foto("05_apos_queda");

        // 6. Coletar todos os cristais, vencer, recomecar, bater recorde
        yield return Seg(0.5f);
        var inicioRodada1 = Time.time;
        int total = GameObject.Find("Cristais").transform.childCount;
        var lista = new List<Transform>();
        foreach (Transform c in GameObject.Find("Cristais").transform) lista.Add(c);
        int antes = 0;
        for (int i = 0; i < lista.Count; i++)
        {
            Teleportar(lista[i].position + Vector3.down * 0.3f);
            yield return Seg(0.4f);
            string txt = Texto("TextoPontos");
            if (txt != "Cristais: " + (antes + 1) + "/" + total) { Falha("Coletar cristal " + (i + 1), "placar mostra '" + txt + "'"); }
            antes++;
        }
        Checar("Coletou todos (placar N/N)", Texto("TextoPontos") == "Cristais: " + total + "/" + total, Texto("TextoPontos"));
        Checar("Cristais somem ao coletar", GameObject.FindObjectsByType<Cristal>(FindObjectsSortMode.None).Length == 0);
        var painel = GameObject.Find("Interface").transform.Find("PainelVitoria").gameObject;
        Checar("Tela de vitoria aparece", painel.activeSelf);
        string vit = Texto("TextoVitoria");
        Checar("Vitoria mostra o tempo", vit.Contains("Tempo:"), vit.Replace("\n", " | "));
        Checar("Vitoria mostra o recorde (opcional)", vit.Contains("Recorde"), vit.Replace("\n", " | "));
        float recorde1 = PlayerPrefs.GetFloat("recorde", -1f);
        Checar("Recorde salvo no PlayerPrefs", recorde1 > 0f, "recorde=" + recorde1.ToString("0.00") + " s");
        string t1 = Texto("TextoTempo"); yield return Seg(1.2f);
        Checar("Cronometro para na vitoria", Texto("TextoTempo") == t1, t1 + " -> " + Texto("TextoTempo"));

        // R recomeca
        TesteCursorAntes.Forcar = false; TesteCursorDepois.VistoPreso = false;
        Segurar(Key.R); yield return null; Soltar(Key.R);
        yield return Seg(1.5f);
        Checar("R recomeca: placar zerado", Texto("TextoPontos").StartsWith("Cristais: 0/"), Texto("TextoPontos"));
        Checar("R recomeca: vitoria some", !GameObject.Find("Interface").transform.Find("PainelVitoria").gameObject.activeSelf);
        Checar("R recomeca: cronometro reiniciou", Texto("TextoTempo") != t1, Texto("TextoTempo"));
        Checar("R recomeca: cristais de volta", GameObject.FindObjectsByType<Cristal>(FindObjectsSortMode.None).Length == total);

        // 2a rodada, mais rapida => novo recorde
        lista.Clear();
        foreach (Transform c in GameObject.Find("Cristais").transform) lista.Add(c);
        foreach (var c in lista) { Teleportar(c.position + Vector3.down * 0.3f); yield return Seg(0.25f); }
        yield return Seg(0.3f);
        float recorde2 = PlayerPrefs.GetFloat("recorde", -1f);
        string vit2 = Texto("TextoVitoria");
        Checar("2a rodada mais rapida => recorde atualizado", recorde2 > 0f && recorde2 < recorde1, recorde1.ToString("0.0") + " -> " + recorde2.ToString("0.0"));
        Checar("Mostra 'Novo recorde!'", vit2.Contains("Novo recorde"), vit2.Replace("\n", " | "));
        Foto("06_vitoria");

        // 7. Esc com o mouse ja solto fecha o jogo (soltar/prender o cursor exige janela com foco; ver relatorio)
        esperandoSair = true;
        Segurar(Key.Escape); yield return null; Soltar(Key.Escape);
        yield return Seg(3f); // se o jogo fechar, o Tick ve que o Play Mode acabou
        esperandoSair = false;
        Falha("Esc (mouse solto) fecha o jogo", "continuou rodando");
    }

    static readonly System.Reflection.FieldInfo campoGiro = typeof(CameraSeguir).GetField("giroHorizontal", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    static void GirarCamera(float graus)
    {
        var cs = Camera.main.GetComponent<CameraSeguir>();
        campoGiro.SetValue(cs, (float)campoGiro.GetValue(cs) + graus);
    }

    static float NormPitch(float x) => x > 180f ? x - 360f : x;

    static Vector3 AcharPico()
    {
        float melhor = -999; Vector3 pico = Vector3.zero;
        for (float x = -150; x <= 150; x += 3) for (float z = -150; z <= 150; z += 3)
            { var p = new Vector3(x, 0, z); float h = Chao(p); if (h > melhor) { melhor = h; pico = new Vector3(x, h, z); } }
        return pico;
    }

    static Vector3 AcharMarFundo()
    {
        for (float r = 100; r < 195; r += 3)
            for (int g = 0; g < 360; g += 15)
            {
                var p = new Vector3(Mathf.Cos(g * Mathf.Deg2Rad) * r, 0, Mathf.Sin(g * Mathf.Deg2Rad) * r);
                if (Chao(p) < -2.3f) return new Vector3(p.x, 0, p.z);
            }
        return new Vector3(190, 0, 190);
    }
}

// No editor sem foco o Unity solta o cursor sozinho; estes dois ajudantes deixam o jogo "ver" o mouse preso
// (como acontece no executavel) e registram o que o jogo fez com o cursor no fim de cada quadro.
[DefaultExecutionOrder(-1000)]
public class TesteCursorAntes : MonoBehaviour
{
    public static bool Forcar, ForcarUmaVez;
    void Update()
    {
        if (Forcar || ForcarUmaVez) Cursor.lockState = CursorLockMode.Locked;
        ForcarUmaVez = false;
    }
}

[DefaultExecutionOrder(1000)]
public class TesteCursorDepois : MonoBehaviour
{
    public static CursorLockMode Estado;
    public static bool VistoPreso;
    public static float LookX;
    void LateUpdate()
    {
        var olhar = InputSystem.actions.FindAction("Player/Look");
        if (olhar != null) LookX = Mathf.Max(LookX, olhar.ReadValue<Vector2>().x);
        Estado = Cursor.lockState;
        if (Estado == CursorLockMode.Locked) VistoPreso = true;
    }
}
