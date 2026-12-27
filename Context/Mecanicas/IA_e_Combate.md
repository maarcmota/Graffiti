# Mecânica — IA e Regras de Combate

Documento de referência das regras de **Inteligência Artificial (stealth/detecção)** e **Combate** de *Zona Show*, consolidando as decisões do GDD, do Vertical Slice Alpha, do backlog de mecânicas e do estado atual implementado no Unity.

---

## 1. Pilares de Design

- **Stealth em primeiro lugar:** toda missão deve poder ser concluída **sem matar nenhum inimigo**. O combate existe como risco, resposta tática ou ferramenta não letal/disruptiva.
- **Immersive Sim objetivo:** priorizar mecânicas diretas e reaproveitáveis (tinta, visão, distração, cobertura) em vez de sistemas burocráticos de uso único.
- **Leitura clara e justa:** o jogador deve entender rapidamente quando está oculto, sendo visto, em alerta ou fora de perigo.
- **Problemas a evitar (estudo de mercado):** IA inconsistente, detecção injusta, bugs de pathfinding, pouca diversidade de inimigos e rotas excessivamente fechadas.

---

## 2. Arquitetura Técnica no Unity

O projeto utiliza o controlador próprio `ZsCharacterController` (baseado no Malbers Animal Controller) com arquitetura modular em camadas (**Opção A**), permitindo prototipar sem NavMesh hoje e evoluir para stealth completo com `MAnimalBrain` depois sem refazer o prefab:

| Camada | Implementação atual (Protótipo) | Evolução planejada (Stealth completo) |
|---|---|---|
| **Corpo e Locomoção** | `MAnimal` (`isPlayer = false`, sem input do jogador), `Stats`, `MDamageable` | Mesmo corpo, adicionando animações/estados de busca, inconsciência e combate |
| **Controle de Movimento IA** | Filho `Simple Follow` (**ativo**): `FollowTarget` + `ZsEnemyVision` (sem NavMesh) | Filho `AI Control and Brain` (**pré-configurado e desativado**): `NavMeshAgent` + `MAnimalAIControl` + `NavMeshSurface` assada na cena |
| **Decisão / Estados** | Lógica direta em `ZsEnemyVision` (visão, alerta, perseguição, atordoamento e perda de visão) | `MAnimalBrain` ligado ao filho `Eyes` com assets `MAIState`, `MTask` e `MAIDecision` |
| **Referência do Jogador** | Auto-detecção de `MAnimal` com `isPlayer = true` | `AITarget` (já presente em `zs Character Controller.prefab`) + Malbers Tag `Player` |

### Assets e scripts atuais

- Prefab base do inimigo: `Assets/ZonaShow/Prefabs/P_ZS_CHAR_Enemy_01.prefab` (variante de `Steve AI Enemy.prefab`).
- Visão e detecção: `Assets/ZonaShow/Scripts/Enemy/ZsEnemyVision.cs`.
- HUD sobre o inimigo: `Assets/ZonaShow/Scripts/Enemy/ZsEnemyStatusHUD.cs`.
- Projétil paintball penetrante: `Assets/ZonaShow/Scripts/Weapons/ZsPaintBallProjectile.cs` (`Assets/ZonaShow/Prefabs/Paint Ball Projectile.prefab`).
- Bomba de atordoamento (flash): `Assets/ZonaShow/Scripts/Weapons/ZsFlashProjectile.cs` (`Assets/ZonaShow/Prefabs/P_ZS_VFX_FlashProjectile_01.prefab`).
- Troca de munição no arco: `Assets/ZonaShow/Scripts/Weapons/ZsBowAmmoController.cs` (em `zs Character Controller.prefab`).
- Combate do jogador (vida 100, knockback 5 m, escudo 1 s + VFX): `Assets/ZonaShow/Scripts/Player/ZsPlayerCombatStatus.cs`.
- HUD de vida e escudo do jogador: `Assets/ZonaShow/Scripts/Player/ZsPlayerHealthHUD.cs` (`Assets/ZonaShow/Prefabs/P_ZS_UI_PlayerHUD_01.prefab`).
- Ataque por contato do inimigo: `Assets/ZonaShow/Scripts/Enemy/ZsEnemyContactAttack.cs` (em `P_ZS_CHAR_Enemy_01.prefab`).
- Registro de inimigos por ID: `Assets/ZonaShow/Scripts/Enemy/ZsEnemyRegistry.cs` (`Assets/ZonaShow/Data/ZsEnemyRegistry.asset`).
- Registro de itens por ID: `Assets/ZonaShow/Scripts/Items/ZsItemRegistry.cs` (`Assets/ZonaShow/Data/ZsItemRegistry.asset`).
- Chat de debug/comandos: `Assets/ZonaShow/Scripts/ChatManager.cs` (`Assets/ZonaShow/Prefabs/P_ZS_UI_Chat_01.prefab`).

---

## 3. Inteligência Artificial (IA) e Stealth

### 3.1 Percepção e Detecção

#### Implementado no protótipo
- **Origem da visão:** transform `Eyes` na altura da cabeça (`y = 1.62`).
- **Cone de visão:** alcance padrão de `18 m` e ângulo total de `110°` (`55°` para cada lado).
- **Percepção periférica:** raio curto de `3 m` em `360°` para evitar que o jogador encoste pelas costas sem ser percebido.
- **Obstrução por cenário:** `Physics.Linecast` dos olhos até o peito (`y = 1.15`) e cabeça (`y = 1.55`) do jogador; paredes, caixas e obstáculos sólidos bloqueiam a visão.
- **Medidor de detecção (`0%` a `100%`):**
  - Enche enquanto o jogador está visível (`awarenessFillRate = 0.65/s`, acelerando quando o jogador está mais próximo).
  - Ao atingir `100%`, o inimigo entra em **Alerta** e ativa o `FollowTarget` para perseguir o jogador.
  - **Reação a dano:** receber dano (ex.: acerto no torso que não abate) leva a detecção imediatamente para `100%` e inicia perseguição.

#### Planejado (GDD e Vertical Slice)
- **Audição / Ruídos:** passos, corridas, ações e impactos de tinta/objetos geram eventos sonoros investigáveis.
- **Iluminação, sombras e visibilidade:** fases em locais abandonados/escuros reduzem visibilidade; agachar, deitar e usar sombras reduzem velocidade e distância de detecção.
- **Tinta como distração:** pintar um ponto/superfície chama a atenção de inimigos próximos para investigar o local.
- **Tinta sobre inimigos (marcação):** acertar tinta em um inimigo o mantém marcado e visível através de paredes.
- **Visualização da área de visão:** exibir o cone de visão dos inimigos quando o jogador permanece parado (desbloqueado por upgrade / visualização diagnóstica no protótipo).

### 3.1.1 Níveis de Ameaça (Escalada Dinâmica por Arma Equipada)

O jogador possui um **Medidor de Nível de Ameaça** (exibido por 3 círculos/estrelas na HUD do jogador em `P_ZS_UI_PlayerHUD_01.prefab`, logo abaixo da barra de vida e escudo), determinado dinamicamente pela arma equipada no momento:

| Nível | Estado | Equipamento de referência | Comportamento dos Inimigos |
|---|---|---|---|
| **Nível 0** | **Pacífico** (`0/3`, verde) | Sem arma equipada / arma guardada | Ignoram o jogador (não acumulam detecção e não atacam). Aproximar-se permite abrir **diálogo simples** (tela única com texto do inimigo e botão de interação). *Regra de desescalada:* se o inimigo já estiver em alerta, guardar a arma só restaura o estado pacífico depois que o jogador o **despistar** (detecção zerar). |
| **Nível 1** | **Não Letal** (`1/3`, amarelo) | Estilingue (`I02`), Arco PaintBall (`I01`) com `ammo flash` | Detectam normalmente e atacam **corpo a corpo** (`ZsEnemyContactAttack`, `50` de dano + knockback de `5 m` + escudo de `1 s`). |
| **Nível 2** | **Letal** (`2/3`, laranja) | Arco PaintBall (`I01`) com `ammo regular` | Inimigos com arma à distância passam a **atirar projéteis** (`50` de dano no jogador), mantendo ataque corpo a corpo se muito próximos. |
| **Nível 3** | **Explosivo** (`3/3`, vermelho) | Granada (`I03`) | Além dos ataques anteriores, inimigos passam também a **arremessar granadas/explosivos** contra o jogador. |

### 3.1.2 Proteção Inicial de Spawn (`5 s`)

Ao iniciar a cena/jogo, o jogador recebe **5 segundos de invencibilidade total** (vida + detecção):
- `ZsPlayerCombatStatus` ativa automaticamente `5 s` de imunidade a dano (exibido na HUD).
- `ZsEnemyVision` ignora o jogador enquanto `IsDetectionImmune` estiver ativo.

### 3.2 Estados da IA e Despiste

#### Fluxo atual no protótipo
1. **Ocioso:** parado, monitorando linha de visão (`Awareness = 0%`).
2. **Detectando:** barra secundária preenchendo (`0% → 99%`) enquanto o jogador permanece visível.
3. **Perseguição (Alerta):** ao chegar em `100%` (ou sofrer dano), persegue o jogador até `stopDistance = 2.0 m` (desacelerando a partir de `4.0 m`).
4. **Despiste por quebra de visão:** ao perder linha de visão, o inimigo mantém o alerta por uma tolerância de `2.0 s` (`loseSightGraceTime`) e depois a detecção decai (`0.25/s`, ~`4 s` até zerar). Ao zerar, a perseguição cessa.
5. **Despiste imediato por atordoamento (`ammo flash`):** a bomba de atordoamento zera a detecção para `0%`, cancela a perseguição na hora e impede nova detecção por `4.0 s` (`IsBlinded`), dando janela limpa para fuga/reposicionamento.
6. **Abatido (`Death`):** ao zerar `Health`, desativa movimento, perseguição, detecção e hitboxes extras, acionando o estado `Death` do `MAnimal`.

#### Fluxo alvo (Stealth completo com `MAnimalBrain` + `NavMesh`)
1. **Patrulha:** percorre waypoints e áreas de patrulha.
2. **Investigação:** desloca-se até a origem de um ruído, distração de tinta ou movimentação suspeita.
3. **Combate / Perseguição:** persegue o jogador ao confirmar detecção, podendo flanquear e cercar em grupo.
4. **Procura:** quando o jogador desaparece, investiga a **Última Posição Conhecida (LKP)** e busca em grupo pelos arredores.
5. **Pós-alerta:** altera padrões de patrulha após um alerta (com possibilidade de reforços e escalada de hostilidade).

### 3.3 Tipos de Inimigos, Padrão de IDs, Estados de Neutralização e Chefes

#### Padrão oficial de IDs de Inimigos e Entidades (`ZsEnemyRegistry`)

Todos os inimigos, chefes, câmeras e NPCs utilizam um **ID canônico** no formato **`<LetraCategoria><2 dígitos>`**, gerado automaticamente em `ZsEnemyRegistry.cs` a partir de `category` (`ZsEnemyCategory`) + `number` (`int >= 1`):

| Prefixo | Categoria (`ZsEnemyCategory`) | Escopo | Exemplos |
|---|---|---|---|
| **`E`** | `Enemy` | Inimigos comuns, patrulha, perseguidores e atiradores | `E01` (Inimigo Básico — `P_ZS_CHAR_Enemy_01`), `E02`, `E03` |
| **`B`** | `Boss` | Chefes de área / missão | `B01`, `B02` |
| **`C`** | `Camera` | Câmeras de vigilância e dispositivos fixos/móveis | `C01`, `C02` |
| **`N`** | `Npc` | NPCs neutros e animais selvagens | `N01`, `N02` |
| **`I`** | `Item` (`ZsItemRegistry`) | Itens, armas, ferramentas e tintas (`id`, `displayName`, `price`) | `I01` (Arco PaintBall), `I02`, `I03` |

- **Fonte única de verdade e normalização:** os registros (`Assets/ZonaShow/Data/ZsEnemyRegistry.asset` e `Assets/ZonaShow/Data/ZsItemRegistry.asset`) indexam cada entrada apenas pelo seu **ID canônico** (`E01`, `B01`, `C01`, `N01`, `I01`), evitando listas manuais de aliases duplicados.
- **Correlação automática de entradas no chat (`/enemy <ID>` e `/item <ID>`):**
  - `ZsEnemyRegistry.TryNormalizeId(...)`: número puro (`1`, `01`) assume `E` → `E01`; `E`/`EN`/`ENEMY` → `E`; `B`/`BS`/`BOSS` → `B`; `C`/`CAM`/`CAMERA` → `C`; `N`/`NPC` → `N`.
  - `ZsItemRegistry.TryNormalizeId(...)`: número puro (`1`, `01`), `I`, `IT` e `ITEM` (`i1`, `i01`, `item1`, `item_01`, `item-1`) convergem todos para **`I01`** (somente por ID, sem busca por nome; use `/item list` para consultar a relação `ID (Nome)`).

#### Estados de neutralização e Chefes (Planejado)

- **Estados de neutralização distintos:**
  - **Dormindo (`zzz`):** neutralizado de forma não letal (ex.: pistola tranquilizante).
  - **Nocauteado (`...`):** incapacitado temporariamente ou atordoado.
  - **Morto (`x`):** eliminado letalmente.
- **Variedade e hierarquia:** inimigos comuns, perseguidores, inimigos exclusivos por área, câmeras de vigilância, modificadores de inimigos (fraco/forte) e NPCs especiais (ex.: viciados em pílulas, animais selvagens).
- **Bosses (regra provisória):**
  - O boss entra em estado raivoso.
  - O jogador o cega utilizando tinta.
  - Cego, o boss investe e colide contra as paredes da arena.
  - Após `3` a `5` colisões, o boss é derrotado.

---

## 4. Regras de Combate

### 4.1 Vida, Hitboxes e Dano do Inimigo (Implementado)

| Regra | Valor / Comportamento atual |
|---|---|
| **Vida máxima do inimigo** | `100` (`Stats` → `Health`, `Min = 0`, `Max = 100`) |
| **Dano no torso / corpo** | `50` (`50 × 1.0` via `MDamageable` na raiz; 2 tiros para abater) |
| **Dano na cabeça (Headshot)** | `100` (`50 × 2.0` via `MDamageable` dedicado em `R_Head`; abate imediato) |
| **Separação de hitboxes** | `CapsuleCollider` da raiz termina em `y = 1.48` (abaixo do pescoço), deixando o `CapsuleCollider` de `R_Head` exposto para acertos limpos na cabeça |
| **Penetração da munição PaintBall** | `ZsPaintBallProjectile` atravessa qualquer número de inimigos em linha, aplicando dano 1 vez por inimigo (com prioridade para o maior multiplicador/headshot no mesmo passo) e segue até atingir e pintar o cenário atrás |
| **Colisão física Jogador ↔ Inimigo e Itens** | Ignorada na matriz de física (`Animal [20] ↔ Enemy [23]`, `Animal [20] ↔ Item [30]` e `Enemy [23] ↔ Item [30]`), permitindo atravessar inimigos e itens coletáveis sem travar, mantendo projéteis e coleta (`MPickUp`) funcionando |

### 4.2 Regras do Jogador, Ataque por Contato e Dificuldade

#### Implementado no protótipo
- **Vida e proteção inicial do jogador:** `100` (`Stats` → `Health`, `Min = 0`, `Max = 100`), exibida na barra de vida no canto superior esquerdo (`P_ZS_UI_PlayerHUD_01.prefab`) junto à barra de escudo e ao medidor de **Nível de Ameaça (0–3)**. Ao iniciar a cena, o jogador ganha **`5.0 s` de invencibilidade de vida e de detecção**.
- **Ataque inimigo por contato (`ZsEnemyContactAttack`):**
  - Mantém a travessia física (`Animal ↔ Enemy` ignorada), mas detecta contato por proximidade horizontal (`contactRadius = 1.05 m`) e sobreposição vertical (`<= 1.6 m`); o `FollowTarget` aproxima até `stopDistance = 0.75 m`.
  - Ao encostar (com o inimigo vivo e não cego pela flash), dispara a animação nativa de ataque do Malbers (`Mode Attack1` — socos/chutes) e causa **`50` de dano** ao jogador (2 contatos = derrota / estado `Death`).
- **Knockback ao receber dano:** o jogador é lançado para trás em **`5.0 m`** (ajustável em `ZsEnemyContactAttack.knockbackDistance`), com verificação de colisão por `CapsuleCast` para parar antes de paredes.
- **Escudo pós-dano (`1.0 s`):** após sofrer contato (e permanecer vivo), o jogador ganha **1 segundo de invulnerabilidade** (`Stats.IsImmune = true` + bloqueio de novos contatos), exibido visualmente por uma bolha translúcida ciano pulsante ao redor do personagem e pela barra secundária de escudo no HUD.

#### Planejado (Vertical Slice / GDD)
- **Sobrevivência e cura:** cura passiva fora de perigo, opção de barra de vida oculta/contextual no jogo final e tela de Game Over com reinício limpo da missão.
- **Dificuldade (3 níveis — Fácil, Médio, Difícil):** altera a vida dos inimigos e o dano recebido pelo jogador.
- **Precisão/DPS inimigo:** previsão de erro intencional calibrado para leitura justa de combate (hitscan/projéteis) e drop contextual de munição quando o jogador ficar sem carga.

### 4.3 Armas, Munições e Gadgets

| Item / Munição | Status | Função e Regras |
|---|---|---|
| **Arco PaintBall — Munição `regular` (`I01`)** | Implementado | **Nível de Ameaça 2 (Letal).** Dispara `Paint Ball Projectile` penetrante: `50` de dano no torso, `100` na cabeça e pinta superfícies compatíveis com PaintIn3D |
| **Arco PaintBall — Munição `flash` (`I01`)** | Implementado | **Nível de Ameaça 1 (Não Letal).** Dispara `P_ZS_VFX_FlashProjectile_01` (bomba de atordoamento): `0` de dano; ao impactar gera clarão em `18 m` que zera a detecção (`0%`) e cega a visão dos inimigos por `4 s` |
| **Estilingue (`I02`)** | Implementado | **Nível de Ameaça 1 (Não Letal).** Ferramenta inicial silenciosa para distração e impactos leves |
| **Granada PaintBall (`I03`)** | Implementado | **Nível de Ameaça 3 (Explosivo).** Item equipável **de uso único** em esfera arremessável com o **mesmo sistema de mira e trajeto do arco** (`MDisplayTrajectory` + `Hit Point` `Cross.mat` + `Aim` via Botão Direito) e **cozimento (*cooking*)** ao segurar o Botão Esquerdo (sem animação de soco); explode usando o mesmo VFX de tinta do paintball + dano em área |
| **Bomba de Pó Colorido (Granada de Fumaça)** | Planejado | Cria nuvem de pó/tinta que incapacita/distrai inimigos e mantém o jogador oculto dentro da nuvem |
| **Pistola Tranquilizante** | Planejado | Arma não letal focada em colocar inimigos em estado dormindo (`zzz`) |
| **Rifle Paint Ball / Bazooka de Tinta** | Planejado | Progressão de armas de tinta com maior alcance/área |
| **Armeiro / Attachments** | Planejado | Progressão RPG por acessórios; mira habilita exibição de números de dano (pequenos e agrupados, desativáveis no menu) |

### 4.4 HUD e Feedback Visual

#### Implementado no protótipo
- **Barra de Vida (superior, vermelha):** exibe `Health` (`0–100`) sobre o inimigo; permanece visível brevemente ao zerar para confirmar o abate e depois some.
- **Barra de Detecção (inferior, amarela → laranja-avermelhada):** exibe `Awareness01` (`0–100%`) imediatamente abaixo da barra de vida.
- **Visibilidade à distância e através de paredes:** Canvas World Space com *billboard* para a câmera, **escala compensada pela distância** (`0.8x` a `3.5x`) e material customizado `M_ZS_UI_AlwaysOnTop.mat` (`ZTest Always`, fila `Overlay`) para que a vida e a detecção do inimigo permaneçam **sempre visíveis mesmo através de paredes e obstáculos**.

#### Planejado
- Exibição diagnóstica / por upgrade da área de visão do inimigo quando o jogador fica parado.
- Números de dano agrupados (habilitados por mira/configuração) e feedback visual de status (cores/bordas piscando para *Stun*, *Poison*, alerta, etc.).
- Câmeras de execução com efeito de câmera lenta.

---

## 5. Comandos de Debug / Hacks de Munição

Os comandos de chat (`/ammo flash`, `/ammo regular` e futuros cheats de IA/combate) estão documentados centralmente em [Debugs_e_Game_Manager.md](Debugs_e_Game_Manager.md).
| `/hack health <int>` | Altera a vida atual do jogador para o valor inteiro informado (ajusta `MaxHealth` se maior que `100`) |
| `/enemy <ID>` | Invoca o inimigo correspondente a `5 m` à frente do jogador (ex.: `/enemy E01` ou `/enemy 1`; use `/enemy list` para listar IDs) |
| `/item <ID>` | Invoca o item à frente do jogador somente por ID (`I01`, `i1`, `item1`, `1`); use `/item list` para ver a relação `ID (Nome)` |

---

## 6. Checklist de Evolução (IA e Combate)

- [x] Criar prefab base do inimigo com estrutura modular Opção A (`Simple Follow` ativo + `AI Control and Brain` pronto)
- [x] Configurar vida do inimigo (`100`) e dano diferenciado do arco (`50` torso / `100` cabeça)
- [x] Implementar penetração da munição de paintball em inimigos e travessia física Jogador ↔ Inimigo
- [x] Implementar barras de Vida e Detecção visíveis à distância e através de paredes sobre o inimigo
- [x] Implementar bomba de atordoamento (`ammo flash`) que zera detecção e alternância via chat (`ammo regular`)
- [x] Implementar vida do jogador (`100`), barra de vida/escudo no HUD, ataque inimigo por contato (`50` de dano + animação `Attack1`), knockback ajustável (`5 m`) e escudo visual (`1 s`)
- [x] Implementar comandos de debug `/hack health <int>` e `/enemy <ID>` com registro de inimigos (`ZsEnemyRegistry`)
- [ ] Implementar perseguição até a Última Posição Conhecida (LKP) ao perder linha de visão
- [ ] Configurar `NavMeshSurface` nas fases e ativar `MAnimalAIControl` + `MAnimalBrain` para desvio de obstáculos e patrulha
- [ ] Implementar percepção sonora (passos, ações e tinta como distração) e estado de investigação
- [ ] Implementar cura passiva fora de perigo e fluxo de Game Over / reinício limpo da missão
- [ ] Implementar modificadores de furtividade (agachar, deitar, iluminação/sombras e esconderijos)
- [ ] Implementar estados de neutralização não letais (`dormindo zzz`, `nocauteado ...`, `morto x`) e arma tranquilizante
- [ ] Implementar visualização do cone de visão dos inimigos quando o jogador fica parado
- [ ] Implementar marcação de inimigos atingidos por tinta (visíveis através de paredes) e Bomba de Pó Colorido (fumaça)
- [ ] Implementar busca em grupo, flanqueamento, alteração de patrulha pós-alerta e câmeras de vigilância
- [ ] Implementar 3 níveis de dificuldade (Fácil, Médio, Difícil) afetando vida e dano
- [ ] Implementar mecânica provisória de Bosses (cegar com tinta + 3 a 5 colisões em paredes)
