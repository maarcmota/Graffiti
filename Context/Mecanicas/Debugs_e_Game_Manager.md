# Mecânica — Debugs e Game Manager

Documento de referência dos sistemas de **Game Manager**, **Debug**, **Chat de Comandos** e **Hacks / Cheats** de *Zona Show*, reunindo o que já está implementado no protótipo e o que está planejado no backlog.

---

## 1. Papel do Game Manager e do Sistema de Debug

- **Agilizar testes e playtests:** permitir trocar munições, alternar comportamentos de IA, pular etapas e inspecionar métricas de sessão sem recompilar ou editar cenas manualmente.
- **Modularidade:** ferramentas de debug e cheats devem ser desacopladas em módulos ativáveis/desativáveis individualmente, podendo ser desligadas em builds de produção ou via menu (*UI Clean*).
- **Suporte ao ciclo central (12 minutos):** o Game Manager coordena o estado da missão, reinício limpo, métricas de tempo, progressão entre base e fase, controles e saves.

---

## 2. Chat de Debug e Hacks Implementados

### 2.1 Estrutura no Unity

- **Prefab do Chat:** `Assets/ZonaShow/Prefabs/P_ZS_UI_Chat_01.prefab` (ancorado no canto inferior esquerdo, com `VerticalLayoutGroup`, `ContentSizeFitter` e auto-scroll).
- **Script principal:** `Assets/ZonaShow/Scripts/ChatManager.cs` + `Assets/ZonaShow/Scripts/ChatMessage.cs`.
- **Controlador de munição no jogador:** `Assets/ZonaShow/Scripts/Weapons/ZsBowAmmoController.cs` (em `Assets/ZonaShow/Prefabs/zs Character Controller.prefab`).
- **EventSystem ativo na cena:** `Chat EventSystem` (`InputSystemUIInputModule`).

### 2.2 Controles do Chat

| Tecla / Ação | Comportamento |
|---|---|
| **`T`** | Foca o campo do chat, libera o cursor e pausa o `InputSource` do jogador enquanto digita |
| **`Enter` / `Numpad Enter`** | Envia a mensagem/comando, executa o hack (se reconhecido) e devolve o controle ao jogador |
| **`Esc`** | Cancela a digitação e devolve o controle ao jogador |

### 2.3 Hacks e Comandos de Chat — Implementados

Todos os comandos **exigem o prefixo `/` obrigatório** no início da mensagem (mensagens sem `/` são enviadas apenas como texto normal) e não diferenciam maiúsculas de minúsculas:

| Comando | Efeito | Prefab / Script acionado |
|---|---|---|
| `/ammo flash` | Equipa a **bomba de atordoamento** no arco (`0` de dano; ao impactar, dispara clarão em `18 m` que zera a detecção dos inimigos para `0%` e bloqueia nova visão por `4 s`) | `P_ZS_VFX_FlashProjectile_01.prefab` (`ZsFlashProjectile.cs`) |
| `/ammo regular` | Restaura o arco para a **munição regular de paintball** penetrante (`50` torso / `100` cabeça + pintura PaintIn3D) | `Paint Ball Projectile.prefab` (`ZsPaintBallProjectile.cs`) |
| `/hack health <valor>` | Ajusta a vida do jogador para o valor inteiro informado (ex.: `/hack health 200`) | `ZsPlayerCombatStatus.cs` |
| `/enemy <ID>` | Invoca o inimigo correspondente na frente do jogador (use `/enemy list` para ver os IDs registrados, como `E01`) | `ZsEnemyRegistry.asset` (`ChatManager.cs`) |
| `/item <ID>` | Invoca o item correspondente na frente do jogador (`I01` Arco PaintBall, `I02` Estilingue, `I03` Granada PaintBall; use `/item list` para listar) | `ZsItemRegistry.asset` (`ChatManager.cs`) |
| `/mask <ID\|equip\|remove>` | Cria pickup da máscara (`/mask M01`), equipa direto (`/mask equip M01`), remove (`/mask remove`) ou lista (`/mask list`) | `ZsMaskRegistry.asset` / `ZsPlayerMaskController.cs` |

> **Comportamento de persistência na sessão:** se o comando for executado antes de equipar o arco coletável (`Bow Collectable PaintBall`), o `ZsBowAmmoController` guarda o modo escolhido e aplica automaticamente assim que o arco for equipado.

---

## 3. Hacks, Cheats e Ferramentas de Debug (Planejado)

Consolidado a partir de `Context/Backlog/Backlog.md` e `Context/Playtest Data Collect.md`:

### 3.1 Comandos de Debug via Chat e Aba de Cheats Modular
- **Aba de Cheats modular (grid animado):** componentes independentes agrupados por função, ativáveis/desativáveis via checkbox ou comando de chat.
- **Desativar features pelo chat de debug:** checkboxes / comandos para ligar ou desligar sistemas em tempo real durante testes.
- **Hacks de IA / Inimigos:**
  - Fazer inimigos dormirem (`zzz`) instantaneamente.
  - Alternar detecção / invisibilidade do jogador ou congelar IA.
  - Exibir/ocultar área de visão diagnóstica dos inimigos.
- **Hacks de Progressão e Inventário:**
  - Marcar features, itens e upgrades como *obtainable* ou *já obtido* via debug.
  - Conceder/zerar tinta, cores, munição ou Níquel para testes rápidos.
- **Hacks de Combate / Teste:**
  - Invulnerabilidade (com feedback visual de escudo VFX para testes de *immersive sim*).
  - Alternar exibição de números de dano (*UI Clean* no menu).

### 3.2 Telemetria de Playtest e Métricas de Debug
- **Cronômetros de sessão:**
  - Tempo total passado na fase.
  - Tempo decorrido desde o último checkpoint.
  - **Pausa automática de tempo quando o jogador fica parado ("Cadeirinha")** / detecção de inatividade em tela.
- **Vigiar repetição por playtime:** acompanhar quanto tempo o jogador passa em cada seção e em puzzles simples (`3` a `5`).
- **Metas de referência de playtest (`Playtest Data Collect.md`):**
  - Tutorial: alvo ~`45 min`.
  - Prólogo: alvo ~`3 h`.
  - Campanha completa: alvo ~`30 h`.

---

## 4. Responsabilidades do Game Manager (Planejado)

- **Ciclo de Missão e Reinício:** garantir que missões voltem ao estado pleno ao serem reiniciadas, gerenciar vitória/extração, derrota (Game Over) e checkpoints.
- **Sistema de Saves:** persistência entre a base (*Zona Show*) e as missões.
- **Mapeamento de Controles:** suporte unificado para **PC (teclado/mouse)** e **Controle (DualSense / PS5)**, incluindo opção de pular áudios e diálogos.
- **Estrutura de Mapa e Instâncias:** navegação entre áreas/instâncias (referência: *FF XIV*), mini-mapa e lista de missões.
- **Gestão de Estado Global:** escalada de hostilidade, dificuldade selecionada (Fácil/Médio/Difícil) e ciclo de horário (Manhã na base → Tarde em missão → Entardecer na base → Noite em missão).

---

## 5. Checklist de Evolução (Debugs e Game Manager)

- [x] Implementar chat de debug na cena jogável (`P_ZS_UI_Chat_01.prefab` + `ChatManager.cs`)
- [x] Implementar hacks de munição e debug via chat (`/ammo flash`, `/ammo regular`, `/hack health <valor>`, `/enemy <ID>` e `/item <ID>` incluindo `I03` Granada, exigindo prefixo `/`)
- [ ] Criar estrutura central de `GameManager` para gerenciar estado de missão, reinício limpo e pausa
- [ ] Implementar aba/painel modular de cheats com checkboxes por grupo de função (ex.: colocar inimigos para dormir, alternar features via debug chat)
- [ ] Implementar flags de debug para marcar features/itens como obtíveis ou já obtidos
- [ ] Implementar cronômetros de debug (tempo na fase, tempo desde último checkpoint e detecção de jogador parado)
- [ ] Mapear controles completos para PC e controle DualSense (PS5) com opção de pular diálogos/áudios
- [ ] Implementar sistema de saves entre a base e as missões
- [ ] Implementar suporte a instâncias de mapa e mini-mapa
- [ ] Adicionar opção de *UI Clean* no menu para desabilitar elementos de debug e números de dano
