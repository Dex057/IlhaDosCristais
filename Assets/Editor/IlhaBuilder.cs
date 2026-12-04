using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Monta o projeto "Ilha dos Cristais" por script (Editor). Use o menu Ilha ou -executeMethod.
// Passo 1: configuração do projeto + TMP. Passo 2: cena completa. Passo 3: build.
public static class IlhaBuilder
{
    const string Pasta = "Assets/Ilha";
    const string CenaPath = "Assets/Scenes/Ilha.unity";
    const float Tam = 400f, Alt = 50f, Y0 = -3f;
    const int ResAltura = 513, ResAlpha = 512, ResDetalhe = 512;

    static TerrainData td;

    // ---------------------------------------------------------------- PASSO 1
    [MenuItem("Ilha/1 - Configurar projeto")]
    public static void Passo1()
    {
        PlayerSettings.productName = "Ilha dos Cristais";
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });

        var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        if (pc != null)
        {
            pc.shadowDistance = 60f;
            pc.shadowCascadeCount = 2;
            EditorUtility.SetDirty(pc);
        }
        AssetDatabase.SaveAssets();

        string ugui = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.unity.ugui").resolvedPath;
        AssetDatabase.ImportPackage(Path.Combine(ugui, "Package Resources", "TMP Essential Resources.unitypackage"), false);

        int espera = 0;
        EditorApplication.update += () =>
        {
            if (++espera > 40 && File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset") && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[Ilha] Passo 1 ok.");
                EditorApplication.Exit(0);
            }
            if (espera > 4000) { Debug.LogError("[Ilha] TMP nao importou."); EditorApplication.Exit(1); }
        };
    }

    // ---------------------------------------------------------------- PASSO 2
    [MenuItem("Ilha/2 - Criar cena")]
    public static void Passo2()
    {
        Random.InitState(1234);
        Directory.CreateDirectory(Pasta + "/Texturas");
        Directory.CreateDirectory(Pasta + "/Materiais");
        Directory.CreateDirectory(Pasta + "/Camadas");
        Directory.CreateDirectory(Pasta + "/Audio");
        Directory.CreateDirectory("Assets/Scenes");
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var terreno = CriarTerreno(out Vector3 inicio, out List<Vector3> posCristais);
        CriarMar();
        CriarCeuLuz();
        CriarPosProcessamento();
        var jogador = CriarJogador(inicio);
        ConfigurarCamera(jogador.transform);
        CriarCristais(posCristais);
        CriarInterface();

        EditorSceneManager.SaveScene(scene, CenaPath);

        // Gera os dados de iluminacao (luz ambiente do ceu) para o executavel.
        var ls = new LightingSettings { autoGenerate = false, lightmapper = LightingSettings.Lightmapper.ProgressiveCPU, bakedGI = false, realtimeGI = false };
        AssetDatabase.CreateAsset(ls, Pasta + "/Iluminacao.lighting");
        Lightmapping.lightingSettings = ls;
        Lightmapping.Bake();
        EditorSceneManager.SaveScene(scene, CenaPath);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(CenaPath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[Ilha] Cena criada: " + CenaPath);
    }

    // ---------------------------------------------------------------- TERRENO
    static float Seamless(float u, float v, float freq, float off)
    {
        float x = u * freq, y = v * freq, w = freq;
        float a = Mathf.PerlinNoise(x + off, y + off);
        float b = Mathf.PerlinNoise(x - w + off, y + off);
        float c = Mathf.PerlinNoise(x - w + off, y - w + off);
        float d = Mathf.PerlinNoise(x + off, y - w + off);
        return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * u * v + d * (1 - u) * v;
    }

    static float Fbm(float u, float v, float freq, int oitavas, float off)
    {
        float soma = 0, amp = 0.5f, total = 0;
        for (int i = 0; i < oitavas; i++)
        {
            soma += Seamless(u, v, freq, off + 100f + i * 37f) * amp;
            total += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return soma / total;
    }

    static Texture2D SalvarTextura(string nome, int n, System.Func<float, float, Color> f, bool normal = false, bool alpha = false)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var cores = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                cores[y * n + x] = f(x / (float)n, y / (float)n);
        t.SetPixels(cores);
        string path = Pasta + "/Texturas/" + nome + ".png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (normal) imp.textureType = TextureImporterType.NormalMap;
        imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        imp.alphaIsTransparency = alpha;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 4;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // O shader do terreno usa o alfa do difuso como brilho: alfa 0 = fosco.
    static Texture2D SalvarTexturaTerreno(string nome, int n, System.Func<float, float, Color> f) =>
        SalvarTextura(nome, n, (u, v) => { var c = f(u, v); c.a = 0f; return c; });

    static TerrainLayer Camada(string nome, Texture2D tex, float tile)
    {
        var l = new TerrainLayer { diffuseTexture = tex, tileSize = new Vector2(tile, tile), smoothness = 0f, metallic = 0f };
        AssetDatabase.CreateAsset(l, Pasta + "/Camadas/" + nome + ".terrainlayer");
        return l;
    }

    // Altura (em metros, nivel do mar = 0) de um ponto do mundo.
    static float AlturaMundo(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float ruido = Mathf.PerlinNoise(x * 0.011f + 100f, z * 0.011f + 100f);
        float rr = r / 160f * (1f + (ruido - 0.5f) * 0.75f);
        float terra = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, rr));
        float baseH = Mathf.Lerp(-2.8f, 7.5f, terra);
        float colinas = (Mathf.PerlinNoise(x * 0.028f + 300f, z * 0.028f + 300f) - 0.5f) * 8f * terra * terra;
        float detalhe = (Mathf.PerlinNoise(x * 0.09f + 700f, z * 0.09f + 700f) - 0.5f) * 0.8f * terra;
        float dx = x - 45f, dz = z + 35f;
        float montanha = 32f * Mathf.Exp(-(dx * dx + dz * dz) / (2f * 36f * 36f));
        float h = baseH + colinas + detalhe + montanha;
        return Mathf.Max(h, -2.8f);
    }

    static float H(float x, float z) => td.GetInterpolatedHeight((x + Tam / 2f) / Tam, (z + Tam / 2f) / Tam) + Y0;
    static float Inclinacao(float x, float z) => td.GetSteepness((x + Tam / 2f) / Tam, (z + Tam / 2f) / Tam);

    static GameObject CriarTerreno(out Vector3 inicio, out List<Vector3> cristais)
    {
        // Relevo
        td = new TerrainData { heightmapResolution = ResAltura, size = new Vector3(Tam, Alt, Tam) };
        var alturas = new float[ResAltura, ResAltura];
        for (int zi = 0; zi < ResAltura; zi++)
            for (int xi = 0; xi < ResAltura; xi++)
            {
                float wx = -Tam / 2f + xi / (ResAltura - 1f) * Tam;
                float wz = -Tam / 2f + zi / (ResAltura - 1f) * Tam;
                alturas[zi, xi] = (AlturaMundo(wx, wz) - Y0) / Alt;
            }
        td.SetHeights(0, 0, alturas);
        AssetDatabase.CreateAsset(td, Pasta + "/Terreno.asset");

        // Texturas procedurais (no lugar do pacote Terrain Sample)
        var grama = SalvarTexturaTerreno("Grama", 512, (u, v) =>
        {
            float n = Fbm(u, v, 6, 4, 1f), f = Fbm(u, v, 48, 2, 9f);
            Color c = Color.Lerp(new Color(0.10f, 0.22f, 0.05f), new Color(0.25f, 0.40f, 0.10f), n);
            return c * Mathf.Lerp(0.75f, 1.25f, f);
        });
        var areia = SalvarTexturaTerreno("Areia", 512, (u, v) =>
        {
            float n = Fbm(u, v, 10, 3, 2f), g = Seamless(u, v, 128, 5f);
            Color c = Color.Lerp(new Color(0.50f, 0.43f, 0.29f), new Color(0.66f, 0.58f, 0.40f), n);
            return c * Mathf.Lerp(0.88f, 1.08f, g);
        });
        var rocha = SalvarTexturaTerreno("Rocha", 512, (u, v) =>
        {
            float n = 1f - Mathf.Abs(2f * Fbm(u, v, 5, 5, 3f) - 1f), f = Fbm(u, v, 32, 3, 8f);
            Color c = Color.Lerp(new Color(0.13f, 0.125f, 0.12f), new Color(0.40f, 0.38f, 0.35f), n * n);
            return c * Mathf.Lerp(0.8f, 1.15f, f);
        });
        var terra = SalvarTexturaTerreno("Terra", 512, (u, v) =>
        {
            float n = Fbm(u, v, 8, 4, 4f), f = Seamless(u, v, 96, 6f);
            Color c = Color.Lerp(new Color(0.24f, 0.16f, 0.10f), new Color(0.38f, 0.27f, 0.16f), n);
            return c * Mathf.Lerp(0.85f, 1.12f, f);
        });
        var fundo = SalvarTexturaTerreno("FundoMar", 512, (u, v) =>
        {
            float n = Fbm(u, v, 8, 4, 12f);
            return Color.Lerp(new Color(0.05f, 0.10f, 0.11f), new Color(0.10f, 0.17f, 0.17f), n);
        });
        td.terrainLayers = new[] { Camada("Grama", grama, 5), Camada("Areia", areia, 4), Camada("Rocha", rocha, 7), Camada("Terra", terra, 5), Camada("FundoMar", fundo, 8) };

        // Pintura das texturas: areia perto do mar, rocha nas encostas, terra em manchas.
        td.alphamapResolution = ResAlpha;
        var mapa = new float[ResAlpha, ResAlpha, 5];
        for (int ay = 0; ay < ResAlpha; ay++)
            for (int ax = 0; ax < ResAlpha; ax++)
            {
                float nx = ax / (ResAlpha - 1f), ny = ay / (ResAlpha - 1f);
                float h = td.GetInterpolatedHeight(nx, ny) + Y0;
                float incl = td.GetSteepness(nx, ny);
                float areiaW = Mathf.Clamp01((2.1f - h) / 1.2f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 34f, incl)));
                float rochaW = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 34f, incl)), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(21f, 27f, h)));
                float terraW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.72f, Mathf.PerlinNoise(nx * 22f + 40f, ny * 22f + 40f))) * 0.8f;
                float w1 = areiaW, w2 = rochaW * (1f - w1), w3 = terraW * (1f - w1) * (1f - w2);
                float fu = Mathf.Clamp01((0.1f - h) / 0.8f);          // fundo do mar: escuro, some na agua
                float k = 1f - fu;
                mapa[ay, ax, 0] = Mathf.Max(0f, 1f - w1 - w2 - w3) * k;
                mapa[ay, ax, 1] = w1 * k;
                mapa[ay, ax, 2] = w2 * k;
                mapa[ay, ax, 3] = w3 * k;
                mapa[ay, ax, 4] = fu;
            }
        td.SetAlphamaps(0, 0, mapa);

        // Posicoes do jogador e dos cristais (antes das arvores, para deixar espaco livre).
        inicio = AcharInicio();
        cristais = AcharCristais(inicio);

        PlantarArvores(inicio, cristais);
        PlantarGrama();

        var go = Terrain.CreateTerrainGameObject(td);
        go.name = "Terreno";
        go.transform.position = new Vector3(-Tam / 2f, Y0, -Tam / 2f);
        var t = go.GetComponent<Terrain>();
        t.detailObjectDistance = 30f;
        t.treeDistance = 400f;
        t.treeBillboardDistance = 2000f; // ponytail: sem billboard, as arvores procedurais nao tem LOD; com o pacote Conifers volte para 80
        t.heightmapPixelError = 8f;

        var vento = new GameObject("Vento").AddComponent<WindZone>();
        vento.windMain = 0.6f;
        vento.windTurbulence = 0.4f;
        return go;
    }

    static Vector3 AcharInicio()
    {
        for (int graus = 200; graus < 560; graus += 7)
        {
            float a = graus * Mathf.Deg2Rad;
            for (float r = 190f; r > 20f; r -= 1f)
            {
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (H(x, z) > 2f)
                {
                    if (Inclinacao(x, z) < 7f && Inclinacao(x + 6, z) < 9f) return new Vector3(x, H(x, z) + 0.3f, z);
                    break;
                }
            }
        }
        return new Vector3(0, 10, 0);
    }

    static List<Vector3> AcharCristais(Vector3 inicio)
    {
        var lista = new List<Vector3>();
        float melhor = -999; Vector3 pico = Vector3.zero;
        for (float x = -150; x <= 150; x += 2) for (float z = -150; z <= 150; z += 2)
            { float h = H(x, z); if (h > melhor) { melhor = h; pico = new Vector3(x, h, z); } }
        lista.Add(pico);

        // 3 na praia, espalhadas em angulos diferentes
        foreach (int baseGraus in new[] { 20, 140, 260 })
            for (int graus = baseGraus; graus < baseGraus + 90; graus += 5)
            {
                float a = graus * Mathf.Deg2Rad; bool ok = false;
                for (float r = 190f; r > 20f; r -= 1f)
                {
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    if (H(x, z) > 0.8f)
                    {
                        var p = new Vector3(x, H(x, z), z);
                        if (Inclinacao(x, z) < 15f && Longe(lista, p, 45f) && (p - inicio).magnitude > 30f) { lista.Add(p); ok = true; }
                        break;
                    }
                }
                if (ok) break;
            }

        // O resto no interior (floresta, atras de morros...)
        for (int tent = 0; tent < 20000 && lista.Count < 10; tent++)
        {
            float x = Random.Range(-130f, 130f), z = Random.Range(-130f, 130f);
            float h = H(x, z);
            var p = new Vector3(x, h, z);
            if (h > 2.5f && h < 16f && Inclinacao(x, z) < 22f && Longe(lista, p, 40f) && (p - inicio).magnitude > 40f) lista.Add(p);
        }
        Debug.Log("[Ilha] Cristais posicionados: " + lista.Count);
        return lista;
    }

    static bool Longe(List<Vector3> lista, Vector3 p, float dist)
    {
        foreach (var q in lista) if ((new Vector2(p.x, p.z) - new Vector2(q.x, q.z)).magnitude < dist) return false;
        return true;
    }

    // ---------------------------------------------------------------- ARVORES E GRAMA
    static Mesh MeshPinheiro(float altura)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
        var tronco = new List<int>(); var folhas = new List<int>();
        const int seg = 12;

        // tronco
        float rb = 0.32f, rt = 0.18f, ht = 2.8f * altura;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
            v.Add(new Vector3(c * rb, 0, s * rb)); n.Add(new Vector3(c, 0, s)); uv.Add(new Vector2(i / (float)seg * 2f, 0));
            v.Add(new Vector3(c * rt, ht, s * rt)); n.Add(new Vector3(c, 0, s)); uv.Add(new Vector2(i / (float)seg * 2f, 2f));
        }
        for (int i = 0; i < seg; i++)
        {
            int b0 = i * 2, t0 = i * 2 + 1, b1 = (i + 1) * 2, t1 = (i + 1) * 2 + 1;
            tronco.AddRange(new[] { b1, t1, t0, b1, t0, b0 });
        }

        // 4 andares de copa em forma de cone
        for (int k = 0; k < 4; k++)
        {
            float y0 = (1.2f + k * 1.4f) * altura, h = 2.5f * altura, r = 2.1f - 0.42f * k;
            float inclH = h, inclV = r; float len = Mathf.Sqrt(inclH * inclH + inclV * inclV);
            int ini = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r, y0, s * r)); n.Add(new Vector3(c * inclH, inclV, s * inclH) / len); uv.Add(new Vector2(i / (float)seg * 3f, 0));
            }
            for (int i = 0; i < seg; i++)
            {
                float am = (i + 0.5f) / seg * Mathf.PI * 2f, c = Mathf.Cos(am), s = Mathf.Sin(am);
                int topo = v.Count;
                v.Add(new Vector3(0, y0 + h, 0)); n.Add(new Vector3(c * inclH, inclV, s * inclH) / len); uv.Add(new Vector2((i + 0.5f) / seg * 3f, 1.5f));
                folhas.AddRange(new[] { ini + i + 1, topo, ini + i });
            }
        }

        var m = new Mesh { name = "Pinheiro" };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
        m.subMeshCount = 2;
        m.SetTriangles(tronco, 0); m.SetTriangles(folhas, 1);
        m.RecalculateBounds();
        return m;
    }

    static Material CriarMaterial(string nome, Color cor, Texture tex = null, float suavidade = 0.1f, bool doisLados = false)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", cor);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", suavidade);
        m.SetFloat("_Metallic", 0f);
        if (doisLados) m.SetFloat("_Cull", 0f);
        AssetDatabase.CreateAsset(m, Pasta + "/Materiais/" + nome + ".mat");
        return m;
    }

    static GameObject PrefabPinheiro(string nome, float altura, Material tronco, Material copa)
    {
        var mesh = MeshPinheiro(altura);
        AssetDatabase.CreateAsset(mesh, Pasta + "/" + nome + ".mesh");
        var go = new GameObject(nome);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { tronco, copa };
        var col = go.AddComponent<CapsuleCollider>();
        col.radius = 0.3f; col.height = 4f * altura; col.center = new Vector3(0, 2f * altura, 0);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Pasta + "/" + nome + ".prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void PlantarArvores(Vector3 inicio, List<Vector3> cristais)
    {
        var texFolha = SalvarTextura("Folhagem", 256, (u, v) =>
        {
            float n = Fbm(u, v, 12, 4, 11f);
            return Color.Lerp(new Color(0.05f, 0.17f, 0.07f), new Color(0.15f, 0.34f, 0.13f), n);
        });
        var matTronco = CriarMaterial("Tronco", new Color(0.28f, 0.18f, 0.10f), null, 0.05f, true);
        var matCopa = CriarMaterial("Folhagem", Color.white, texFolha, 0.05f, true);
        var protos = new[]
        {
            new TreePrototype { prefab = PrefabPinheiro("Pinheiro_Pequeno", 0.65f, matTronco, matCopa) },
            new TreePrototype { prefab = PrefabPinheiro("Pinheiro_Medio", 1f, matTronco, matCopa) },
            new TreePrototype { prefab = PrefabPinheiro("Pinheiro_Alto", 1.4f, matTronco, matCopa) },
        };
        td.treePrototypes = protos;

        var arvores = new List<TreeInstance>();
        for (int tent = 0; tent < 30000 && arvores.Count < 900; tent++)
        {
            float x = Random.Range(-190f, 190f), z = Random.Range(-190f, 190f);
            float h = H(x, z);
            if (h < 2.2f || h > 21f || Inclinacao(x, z) > 27f) continue;                 // nada na areia, nem nas rochas
            float floresta = Mathf.PerlinNoise(x * 0.018f + 50f, z * 0.018f + 50f);
            if (floresta < 0.5f || Random.value > Mathf.InverseLerp(0.5f, 0.7f, floresta) * 0.6f + 0.12f) continue;
            var p = new Vector3(x, h, z);
            if ((p - inicio).magnitude < 7f) continue;
            bool perto = false;
            foreach (var c in cristais) if ((new Vector2(c.x, c.z) - new Vector2(x, z)).magnitude < 3.5f) { perto = true; break; }
            if (perto) continue;
            arvores.Add(new TreeInstance
            {
                prototypeIndex = Random.Range(0, 3),
                position = new Vector3((x + Tam / 2f) / Tam, (h - Y0) / Alt, (z + Tam / 2f) / Tam),
                widthScale = Random.Range(0.8f, 1.25f),
                heightScale = Random.Range(0.85f, 1.2f),
                rotation = Random.Range(0f, Mathf.PI * 2f),
                color = Color.white,
                lightmapColor = Color.white,
            });
        }
        td.treeInstances = arvores.ToArray();
        Debug.Log("[Ilha] Arvores: " + arvores.Count);
    }

    // Gera uma textura de planta (lâminas de grama) com transparência.
    static Texture2D TexturaPlanta(string nome, int lam, float largura, float alturaMin, float alturaMax, float curva, Color escuro, Color claro, int semente)
    {
        const int N = 128;
        var rnd = new System.Random(semente);
        var lamX = new float[lam]; var lamH = new float[lam]; var lamC = new float[lam]; var lamW = new float[lam];
        for (int i = 0; i < lam; i++)
        {
            lamX[i] = 0.5f + ((float)rnd.NextDouble() - 0.5f) * 0.55f;
            lamH[i] = alturaMin + (float)rnd.NextDouble() * (alturaMax - alturaMin);
            lamC[i] = ((float)rnd.NextDouble() - 0.5f) * 2f * curva;
            lamW[i] = largura * (0.7f + (float)rnd.NextDouble() * 0.6f);
        }
        return SalvarTextura(nome, N, (u, v) =>
        {
            for (int i = 0; i < lam; i++)
            {
                float t = v / lamH[i];
                if (t > 1f) continue;
                float cx = lamX[i] + lamC[i] * t * t;
                float meia = lamW[i] * (1f - t * 0.92f);
                if (Mathf.Abs(u - cx) < meia)
                {
                    Color c = Color.Lerp(escuro, claro, t);
                    c.a = 1f;
                    return c;
                }
            }
            return new Color(escuro.r, escuro.g, escuro.b, 0f);
        }, false, true);
    }

    static void PlantarGrama()
    {
        td.SetDetailResolution(ResDetalhe, 16);
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);   // valor da camada = nº de plantas por celula
        var texA = TexturaPlanta("Planta_Grama", 9, 0.020f, 0.55f, 0.95f, 0.10f, new Color(0.10f, 0.24f, 0.05f), new Color(0.40f, 0.58f, 0.16f), 1);
        var texB = TexturaPlanta("Planta_Tufo", 5, 0.045f, 0.35f, 0.6f, 0.18f, new Color(0.09f, 0.22f, 0.06f), new Color(0.32f, 0.50f, 0.15f), 2);
        var texC = TexturaPlanta("Planta_Samambaia", 7, 0.05f, 0.5f, 0.8f, 0.30f, new Color(0.05f, 0.18f, 0.06f), new Color(0.22f, 0.45f, 0.14f), 3);

        // Malha em cruz (2 quads) + material Simple Lit com alpha clipping e GPU Instancing, como no roteiro.
        var malha = new Mesh { name = "PlantaCruz" };
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var ts = new List<int>();
        foreach (float ang in new[] { 0f, 90f })
        {
            var rot = Quaternion.Euler(0, ang, 0); int q0 = vs.Count;
            vs.Add(rot * new Vector3(-0.5f, 0, 0)); vs.Add(rot * new Vector3(0.5f, 0, 0)); vs.Add(rot * new Vector3(0.5f, 1, 0)); vs.Add(rot * new Vector3(-0.5f, 1, 0));
            for (int k = 0; k < 4; k++) ns.Add(Vector3.up);   // normal para cima: mesma luz do chao
            us.Add(new Vector2(0, 0)); us.Add(new Vector2(1, 0)); us.Add(new Vector2(1, 1)); us.Add(new Vector2(0, 1));
            ts.AddRange(new[] { q0, q0 + 2, q0 + 1, q0, q0 + 3, q0 + 2 });
        }
        malha.SetVertices(vs); malha.SetNormals(ns); malha.SetUVs(0, us); malha.SetTriangles(ts, 0); malha.RecalculateBounds();
        AssetDatabase.CreateAsset(malha, Pasta + "/PlantaCruz.mesh");

        GameObject PrefabPlanta(string nome, Texture2D tex)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetColor("_SpecColor", Color.black);
            m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, Pasta + "/Materiais/" + nome + ".mat");
            var go = new GameObject(nome);
            go.AddComponent<MeshFilter>().sharedMesh = malha;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            var pf = PrefabUtility.SaveAsPrefabAsset(go, Pasta + "/" + nome + ".prefab");
            Object.DestroyImmediate(go);
            return pf;
        }

        DetailPrototype Proto(GameObject prefab, float minL, float maxL, float minA, float maxA) => new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            useInstancing = true,
            renderMode = DetailRenderMode.VertexLit,
            minWidth = minL, maxWidth = maxL, minHeight = minA, maxHeight = maxA,
            noiseSpread = 0.4f,
            density = 1f,
        };
        td.detailPrototypes = new[]
        {
            Proto(PrefabPlanta("Grama_A_Leve", texA), 0.9f, 1.4f, 0.7f, 1.1f),
            Proto(PrefabPlanta("Grama_B_Leve", texB), 0.9f, 1.4f, 0.6f, 0.9f),
            Proto(PrefabPlanta("Samambaia_Leve", texC), 1.2f, 1.8f, 0.8f, 1.3f),
        };

        // Densidades baixas de proposito: grama demais deixa o jogo lento.
        var a = new int[ResDetalhe, ResDetalhe]; var b = new int[ResDetalhe, ResDetalhe]; var c = new int[ResDetalhe, ResDetalhe];
        var rnd = new System.Random(7);
        for (int y = 0; y < ResDetalhe; y++)
            for (int x = 0; x < ResDetalhe; x++)
            {
                float nx = x / (ResDetalhe - 1f), ny = y / (ResDetalhe - 1f);
                float wx = nx * Tam - Tam / 2f, wz = ny * Tam - Tam / 2f;
                float h = td.GetInterpolatedHeight(nx, ny) + Y0;
                if (h < 2.3f || h > 20f || td.GetSteepness(nx, ny) > 28f) continue;
                float campo = Mathf.PerlinNoise(wx * 0.03f + 200f, wz * 0.03f + 200f);
                float floresta = Mathf.PerlinNoise(wx * 0.018f + 50f, wz * 0.018f + 50f);
                if (rnd.NextDouble() < 0.35 + campo * 0.35) a[y, x] = 1 + (int)(campo * 2f);
                if (campo > 0.45f && rnd.NextDouble() < 0.12) b[y, x] = 1;
                if (floresta > 0.5f && rnd.NextDouble() < 0.10) c[y, x] = 1;
            }
        td.SetDetailLayer(0, 0, 0, a);
        td.SetDetailLayer(0, 0, 1, b);
        td.SetDetailLayer(0, 0, 2, c);
    }

    // ---------------------------------------------------------------- MAR, CEU, LUZ
    static void CriarMar()
    {
        var ondas = SalvarTextura("Ondas_Normal", 256, (u, v) =>
        {
            const float e = 1f / 256f;
            float Hh(float uu, float vv) => Fbm(Mathf.Repeat(uu, 1f), Mathf.Repeat(vv, 1f), 6, 4, 21f);
            float dx = (Hh(u + e, v) - Hh(u - e, v)) * 6f, dy = (Hh(u, v + e) - Hh(u, v - e)) * 6f;
            var nrm = new Vector3(-dx, -dy, 1f).normalized;
            return new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
        }, true);

        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Agua" };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_NORMALMAP");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetColor("_BaseColor", new Color32(26, 82, 92, 210));
        m.SetFloat("_Smoothness", 0.93f);
        m.SetTexture("_BumpMap", ondas);
        m.SetFloat("_BumpScale", 0.6f);
        m.SetTextureScale("_BaseMap", new Vector2(40, 40));
        m.SetTextureScale("_BumpMap", new Vector2(40, 40));
        AssetDatabase.CreateAsset(m, Pasta + "/Materiais/Agua.mat");

        var mar = GameObject.CreatePrimitive(PrimitiveType.Plane);
        mar.name = "Mar";
        mar.transform.position = Vector3.zero;
        mar.transform.localScale = new Vector3(300, 1, 300);
        Object.DestroyImmediate(mar.GetComponent<MeshCollider>());
        var r = mar.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        mar.AddComponent<AguaAnimada>();
    }

    static void CriarCeuLuz()
    {
        var sol = Object.FindFirstObjectByType<Light>();
        sol.name = "Sol";
        sol.type = LightType.Directional;
        sol.transform.rotation = Quaternion.Euler(32, -35, 0);
        sol.color = new Color32(255, 237, 209, 255);
        sol.intensity = 1.6f;
        sol.shadows = LightShadows.Soft;
        if (sol.GetComponent<UniversalAdditionalLightData>() == null) sol.gameObject.AddComponent<UniversalAdditionalLightData>();

        var ceu = new Material(Shader.Find("Skybox/Procedural")) { name = "Ceu" };
        ceu.SetFloat("_SunSize", 0.035f);
        ceu.SetFloat("_SunSizeConvergence", 6f);
        ceu.SetFloat("_AtmosphereThickness", 0.85f);
        ceu.SetColor("_SkyTint", new Color32(115, 140, 179, 255));
        ceu.SetColor("_GroundColor", new Color32(51, 89, 102, 255));
        ceu.SetFloat("_Exposure", 1.25f);
        AssetDatabase.CreateAsset(ceu, Pasta + "/Materiais/Ceu.mat");

        RenderSettings.skybox = ceu;
        RenderSettings.sun = sol;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color32(179, 201, 219, 255);
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0016f;
        DynamicGI.UpdateEnvironment();
    }

    static void CriarPosProcessamento()
    {
        var perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(perfil, Pasta + "/PosProcessamento.asset");

        T Add<T>() where T : VolumeComponent
        {
            var c = perfil.Add<T>(true);
            AssetDatabase.AddObjectToAsset(c, perfil);
            return c;
        }
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bloom = Add<Bloom>();
        bloom.threshold.Override(1f); bloom.intensity.Override(0.6f); bloom.scatter.Override(0.65f);
        var cor = Add<ColorAdjustments>();
        cor.postExposure.Override(0.15f); cor.contrast.Override(12f); cor.saturation.Override(12f);
        Add<Vignette>().intensity.Override(0.22f);
        EditorUtility.SetDirty(perfil);
        AssetDatabase.SaveAssets();

        var go = new GameObject("Pos Processamento");
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = perfil;
    }

    static void ConfigurarCamera(Transform alvo)
    {
        var cam = Camera.main;
        cam.farClipPlane = 1500f;
        cam.clearFlags = CameraClearFlags.Skybox;
        var dados = cam.GetUniversalAdditionalCameraData();
        dados.renderPostProcessing = true;
        dados.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var seguir = cam.gameObject.AddComponent<CameraSeguir>();
        var so = new SerializedObject(seguir);
        so.FindProperty("alvo").objectReferenceValue = alvo;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- JOGADOR
    static GameObject Parte(Transform pai, string nome, PrimitiveType tipo, Vector3 pos, Vector3 escala, Material mat)
    {
        var g = GameObject.CreatePrimitive(tipo);
        g.name = nome;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(pai, false);
        g.transform.localPosition = pos;
        g.transform.localScale = escala;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    static GameObject CriarJogador(Vector3 pos)
    {
        var roupa = CriarMaterial("Camisa", new Color(0.9f, 0.45f, 0.1f));
        var calca = CriarMaterial("Calca", new Color(0.15f, 0.2f, 0.4f));
        var pele = CriarMaterial("Pele", new Color(0.85f, 0.65f, 0.5f));
        var detalhe = CriarMaterial("Nariz", new Color(0.95f, 0.9f, 0.2f));

        var j = new GameObject("Jogador") { tag = "Player" };
        j.transform.position = pos;
        var cc = j.AddComponent<CharacterController>();
        cc.center = new Vector3(0, 0.93f, 0); cc.radius = 0.28f; cc.height = 1.8f; cc.slopeLimit = 50f; cc.stepOffset = 0.3f;

        Parte(j.transform, "Tronco", PrimitiveType.Capsule, new Vector3(0, 1.15f, 0), new Vector3(0.42f, 0.3f, 0.28f), roupa);
        Parte(j.transform, "Cabeca", PrimitiveType.Sphere, new Vector3(0, 1.62f, 0), Vector3.one * 0.3f, pele);
        Parte(j.transform, "Nariz", PrimitiveType.Cube, new Vector3(0, 1.62f, 0.15f), new Vector3(0.06f, 0.06f, 0.1f), detalhe);

        Transform Membro(string nome, float x, float y, float comp, float larg, Material mat)
        {
            var piv = new GameObject(nome).transform;
            piv.SetParent(j.transform, false);
            piv.localPosition = new Vector3(x, y, 0);
            Parte(piv, "Forma", PrimitiveType.Capsule, new Vector3(0, -comp / 2f, 0), new Vector3(larg, comp / 2f, larg), mat);
            return piv;
        }
        var be = Membro("BracoEsquerdo", -0.3f, 1.4f, 0.6f, 0.13f, roupa);
        var bd = Membro("BracoDireito", 0.3f, 1.4f, 0.6f, 0.13f, roupa);
        var pe = Membro("PernaEsquerda", -0.12f, 0.85f, 0.8f, 0.17f, calca);
        var pd = Membro("PernaDireita", 0.12f, 0.85f, 0.8f, 0.17f, calca);

        j.AddComponent<PlayerController>();
        var anim = j.AddComponent<BonecoAnimado>();
        var so = new SerializedObject(anim);
        so.FindProperty("bracoEsquerdo").objectReferenceValue = be;
        so.FindProperty("bracoDireito").objectReferenceValue = bd;
        so.FindProperty("pernaEsquerda").objectReferenceValue = pe;
        so.FindProperty("pernaDireita").objectReferenceValue = pd;
        so.ApplyModifiedPropertiesWithoutUndo();
        return j;
    }

    // ---------------------------------------------------------------- CRISTAIS
    static AudioClip CriarSomColeta()
    {
        const int taxa = 44100;
        int n = (int)(taxa * 0.55f);
        var dados = new byte[44 + n * 2];
        void W(int off, string s) { for (int i = 0; i < s.Length; i++) dados[off + i] = (byte)s[i]; }
        void I(int off, int val, int bytes) { for (int i = 0; i < bytes; i++) dados[off + i] = (byte)((val >> (8 * i)) & 0xFF); }
        W(0, "RIFF"); I(4, 36 + n * 2, 4); W(8, "WAVE"); W(12, "fmt "); I(16, 16, 4); I(20, 1, 2); I(22, 1, 2);
        I(24, taxa, 4); I(28, taxa * 2, 4); I(32, 2, 2); I(34, 16, 2); W(36, "data"); I(40, n * 2, 4);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)taxa;
            float nota1 = Mathf.Sin(2 * Mathf.PI * 880f * t) * Mathf.Exp(-t * 7f);
            float t2 = Mathf.Max(0, t - 0.09f);
            float nota2 = t > 0.09f ? Mathf.Sin(2 * Mathf.PI * 1320f * t2) * Mathf.Exp(-t2 * 6f) : 0f;
            short s = (short)(Mathf.Clamp((nota1 + nota2) * 0.45f, -1f, 1f) * 32767);
            I(44 + i * 2, s, 2);
        }
        string path = Pasta + "/Audio/Coleta.wav";
        File.WriteAllBytes(path, dados);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static void CriarCristais(List<Vector3> posicoes)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Cristal" };
        mat.SetColor("_BaseColor", new Color32(13, 153, 217, 255));
        mat.SetFloat("_Smoothness", 0.9f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", ((Color)new Color32(26, 179, 255, 255)).linear * 1.41f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(mat, Pasta + "/Materiais/Cristal.mat");

        var raiz = new GameObject("Cristal");
        var box = raiz.AddComponent<BoxCollider>();
        box.isTrigger = true; box.size = new Vector3(1.2f, 1.6f, 1.2f);
        var cris = raiz.AddComponent<Cristal>();
        var so = new SerializedObject(cris);
        so.FindProperty("somColeta").objectReferenceValue = CriarSomColeta();
        so.ApplyModifiedPropertiesWithoutUndo();

        var forma = GameObject.CreatePrimitive(PrimitiveType.Cube);
        forma.name = "Forma";
        Object.DestroyImmediate(forma.GetComponent<BoxCollider>());
        forma.transform.SetParent(raiz.transform, false);
        forma.transform.localRotation = Quaternion.Euler(45, 0, 45);
        forma.transform.localScale = new Vector3(0.45f, 0.7f, 0.45f);
        forma.GetComponent<MeshRenderer>().sharedMaterial = mat;

        var luz = new GameObject("Brilho");
        luz.transform.SetParent(raiz.transform, false);
        var l = luz.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color32(77, 217, 255, 255); l.range = 5f; l.intensity = 3f; l.shadows = LightShadows.None;
        luz.AddComponent<UniversalAdditionalLightData>();

        var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, Pasta + "/Cristal.prefab");
        Object.DestroyImmediate(raiz);

        var pai = new GameObject("Cristais").transform;
        int i = 1;
        foreach (var p in posicoes)
        {
            var c = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            c.name = "Cristal " + i++;
            c.transform.position = p + Vector3.up * 1.2f;
        }
    }

    // ---------------------------------------------------------------- INTERFACE
    static TextMeshProUGUI CriarTexto(Transform pai, string nome, int tamanho, TextAlignmentOptions alinh, Material contorno)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        go.transform.SetParent(pai, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = tamanho;
        t.fontStyle = FontStyles.Bold;
        t.color = Color.white;
        t.alignment = alinh;
        if (contorno != null) t.fontSharedMaterial = contorno;
        return t;
    }

    static void CriarInterface()
    {
        var contorno = AssetDatabase.LoadAssetAtPath<Material>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Outline.mat");
        var raiz = new GameObject("Interface", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        raiz.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = raiz.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var pontos = CriarTexto(raiz.transform, "TextoPontos", 48, TextAlignmentOptions.TopLeft, contorno);
        var rp = pontos.rectTransform;
        rp.anchorMin = rp.anchorMax = rp.pivot = new Vector2(0, 1);
        rp.anchoredPosition = new Vector2(40, -30); rp.sizeDelta = new Vector2(800, 80);

        var tempo = CriarTexto(raiz.transform, "TextoTempo", 48, TextAlignmentOptions.TopRight, contorno);
        var rt = tempo.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
        rt.anchoredPosition = new Vector2(-40, -30); rt.sizeDelta = new Vector2(800, 80);

        var painel = new GameObject("PainelVitoria", typeof(RectTransform), typeof(Image));
        painel.transform.SetParent(raiz.transform, false);
        painel.GetComponent<Image>().color = new Color(0, 0, 0, 150 / 255f);
        var rpv = (RectTransform)painel.transform;
        rpv.anchorMin = Vector2.zero; rpv.anchorMax = Vector2.one; rpv.offsetMin = rpv.offsetMax = Vector2.zero;

        var vit = CriarTexto(painel.transform, "TextoVitoria", 64, TextAlignmentOptions.Center, contorno);
        var rv = vit.rectTransform;
        rv.anchorMin = Vector2.zero; rv.anchorMax = Vector2.one; rv.offsetMin = rv.offsetMax = Vector2.zero;
        painel.SetActive(false);

        var gm = new GameObject("GameManager");
        var g = gm.AddComponent<GameManager>();
        gm.AddComponent<ContadorFPS>();
        var so = new SerializedObject(g);
        so.FindProperty("textoPontos").objectReferenceValue = pontos;
        so.FindProperty("textoTempo").objectReferenceValue = tempo;
        so.FindProperty("painelVitoria").objectReferenceValue = painel;
        so.FindProperty("textoVitoria").objectReferenceValue = vit;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- PASSO 3: BUILD
    [MenuItem("Ilha/3 - Build Windows")]
    public static void Passo3()
    {
        Directory.CreateDirectory("Builds");
        var rel = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { CenaPath },
            locationPathName = "Builds/IlhaDosCristais.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        Debug.Log("[Ilha] Build: " + rel.summary.result + " erros=" + rel.summary.totalErrors);
        EditorApplication.Exit(rel.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    public static void Sonda()
    {
        var t = AssetDatabase.LoadAssetAtPath<TerrainData>(Pasta + "/Terreno.asset");
        Debug.Log("[Ilha] detalhes protos=" + t.detailPrototypes.Length + " res=" + t.detailResolution + " patch=" + t.detailResolutionPerPatch);
        for (int l = 0; l < t.detailPrototypes.Length; l++)
        {
            var d = t.GetDetailLayer(0, 0, t.detailWidth, t.detailHeight, l);
            long soma = 0; foreach (var v in d) soma += v;
            var pr = t.detailPrototypes[l];
            Debug.Log("[Ilha] camada " + l + " soma=" + soma);
        }
        Debug.Log("[Ilha] arvores=" + t.treeInstanceCount);
        EditorApplication.Exit(0);
    }

    // Fotos da cena (conferencia visual, funciona em batchmode com GPU). Espera alguns quadros por foto.
    public static void Capturar()
    {
        EditorSceneManager.OpenScene(CenaPath);
        string dir = "Capturas";
        foreach (var a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-shotDir=")) dir = a.Substring(9);
        Directory.CreateDirectory(dir);
        var cam = Camera.main;
        var jog = GameObject.Find("Jogador").transform;
        var cr = GameObject.Find("Cristais").transform;
        var fotos = new List<(Vector3, Quaternion, string)>
        {
            (new Vector3(0, 170, -330), Quaternion.Euler(28, 0, 0), "aerea"),
            (jog.position + new Vector3(-3, 2.5f, -5), Quaternion.Euler(12, 30, 0), "jogador"),
            (cr.GetChild(0).position + new Vector3(-6, 3, -8), Quaternion.Euler(14, 35, 0), "cristal_pico"),
            (cr.GetChild(5).position + new Vector3(0, 1.0f, -6), Quaternion.Euler(8, 0, 0), "interior"),
            (cr.GetChild(7).position + new Vector3(-4, 3.5f, -9), Quaternion.Euler(14, 25, 0), "interior2"),
            (cr.GetChild(8).position + new Vector3(2, 0.5f, -4), Quaternion.Euler(6, -20, 0), "interior3"),
        };
        int tick = 0, idx = -1;
        EditorApplication.update += () =>
        {
            if (++tick % 40 != 0) return;
            if (idx >= 0) Foto(cam, fotos[idx].Item1, fotos[idx].Item2, dir + "/" + fotos[idx].Item3 + ".png");
            idx++;
            if (idx >= fotos.Count) { EditorApplication.Exit(0); return; }
            cam.transform.SetPositionAndRotation(fotos[idx].Item1, fotos[idx].Item2);
            SceneView.RepaintAll();
        };
    }

    static void Foto(Camera cam, Vector3 pos, Quaternion rot, string arquivo)
    {
        cam.transform.SetPositionAndRotation(pos, rot);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        for (int i = 0; i < 3; i++) cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(arquivo, tex.EncodeToPNG());
        cam.targetTexture = null; RenderTexture.active = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        Debug.Log("[Ilha] Foto: " + arquivo);
    }
}
