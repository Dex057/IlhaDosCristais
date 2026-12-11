# Relatório de testes — Ilha dos Cristais

Teste automático de **Play Mode** no Unity 6000.3.22f1 (`Assets/Editor/IlhaTesteJogo.cs`).
Ele cria teclado e mouse virtuais e joga de verdade: anda, corre, pula, cai no mar, coleta os cristais,
vence, aperta R, bate o recorde e sai com Esc.

Como rodar:

```
Unity -batchmode -projectPath . -executeMethod IlhaTesteJogo.Rodar -logFile teste.log -shotDir=Capturas
```

Resultado da última execução: **36 ok, 0 falhas** (código de saída 0).

| | Teste | Medido |
|---|---|---|
| ✅ | Nasce no chao e nao cai | y=2,06 chao=2,01 |
| ✅ | Camera em 3a pessoa (~5 m atras) | dist=5,00 |
| ✅ | Placar inicial 0/N | Cristais: 0/10 |
| ✅ | Andar (W): ~2 m/s | 4,00 m em 2 s |
| ✅ | Andar (W): vai para onde a camera olha | dot=1,00 |
| ✅ | Correr (Shift+W): ~5,3 m/s e mais rapido que andar | 10,60 m em 2 s (andar=4,00) |
| ✅ | Tras (S) | dot=1,00 dist=1,60 |
| ✅ | Esquerda (A) | dot=1,00 |
| ✅ | Direita (D) | dot=1,00 |
| ✅ | Personagem vira para a direcao do movimento | erro=0,0 graus |
| ✅ | Pular (Espaco): ~1,2 m | subiu 1,15 m |
| ✅ | Volta ao chao depois do pulo | grounded=True |
| ✅ | Nao pula duas vezes no ar | pico=1,15 m |
| ✅ | Mouse X chega na acao Look (direita = positivo) | maior leitura=60,00 |
| ✅ | Camera gira com o giro horizontal | girou 35,0 graus (esperado 35) |
| ✅ | Depois de girar, W segue a camera | dot=1,00 |
| ✅ | Floresta: camera nunca cola no personagem (>= 3 m) | minimo=5,00 m em 420 quadros |
| ✅ | Floresta: camera nunca entra no chao | altura minima sobre o chao=2,22 |
| ✅ | Encosta: camera nunca entra no chao | altura minima=0,30 |
| ✅ | Encosta: camera nunca dentro da cabeca (>= 1 m) | minimo=4,37 |
| ✅ | Cair no mar fundo => volta ao inicio | dist ao inicio=0,00 y=2,06 |
| ✅ | Coletou todos (placar N/N) | Cristais: 10/10 |
| ✅ | Cristais somem ao coletar |  |
| ✅ | Tela de vitoria aparece |  |
| ✅ | Vitoria mostra o tempo | Você encontrou todos os cristais! / Tempo: 00:52 / Recorde: 00:52 (Novo recorde!) /  / Aperte R para jogar de novo |
| ✅ | Vitoria mostra o recorde (opcional) | Você encontrou todos os cristais! / Tempo: 00:52 / Recorde: 00:52 (Novo recorde!) /  / Aperte R para jogar de novo |
| ✅ | Recorde salvo no PlayerPrefs | recorde=52,09 s |
| ✅ | Cronometro para na vitoria | Tempo: 00:52 -> Tempo: 00:52 |
| ✅ | R recomeca: placar zerado | Cristais: 0/10 |
| ✅ | R recomeca: vitoria some |  |
| ✅ | R recomeca: cronometro reiniciou | Tempo: 00:01 |
| ✅ | R recomeca: cristais de volta |  |
| ✅ | 2a rodada mais rapida => recorde atualizado | 52,1 -> 3,7 |
| ✅ | Mostra 'Novo recorde!' | Você encontrou todos os cristais! / Tempo: 00:03 / Recorde: 00:03 (Novo recorde!) /  / Aperte R para jogar de novo |
| ✅ | Esc (mouse solto) fecha o jogo | o Play Mode parou |
| ✅ | Console sem erros | 0 erro(s) |

## O que mudou nesta versão
- **Câmera** (`CameraSeguir`): o `main` usava `Linecast` contra tudo e, correndo na floresta, a câmera pulava para dentro da
  cabeça do jogador (mínimo medido de 1,72 m). Agora só o relevo empurra a câmera (mínimo de 5,00 m na floresta e 4,37 m na encosta;
  nunca entra no chão). O teste falha com a câmera antiga e passa com a nova.
- **Opcional — Recorde de tempo** (`GameManager`): o melhor tempo fica salvo (`PlayerPrefs`) e aparece na tela de vitória, com "Novo recorde!".
- **`PlayerController`**: `minMoveDistance = 0`. O padrão do Unity (0,001 m) ignora movimentos pequenos, e com FPS muito alto o personagem não andava nem detectava o chão.

## O que o teste automático não cobre
- **Mouse preso / Esc solta o mouse / clique prende de novo**: o Unity só trava o cursor numa janela com foco, então isso precisa ser
  conferido à mão no executável (o código de `GameManager` e `CameraSeguir` para isso não mudou).
  O teste confere que o mouse chega na ação `Look` e que o Esc com o mouse solto fecha o jogo.
- **Execução do `.exe` no Wine**: o Wine desta máquina de desenvolvimento não inicializa (nem com prefixo novo), então o `.exe`
  não foi aberto aqui. O build de Windows é gerado com sucesso (0 erros), com D3D11.
