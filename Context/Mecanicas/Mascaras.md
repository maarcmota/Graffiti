# Mecânica — Máscaras (Pipeline Blender → Unity)

Documento de referência do sistema de **Máscaras** de *Zona Show* (~20 máscaras planejadas), cobrindo a arquitetura já implementada no Unity, o fluxo de modelagem/rigging/weight groups no Blender (usando a **Máscara de Cachorro** como referência) e a integração com o personagem **João**.

---

## 1. Visão Geral

- **Escopo:** cerca de **20 máscaras** equipáveis (`M01` até `M20`), cada uma com visual próprio na cabeça do jogador, versão coletável no mundo e modificadores passivos opcionais (ou efeitos contextuais de gameplay, como animais selvagens não fugirem usando a máscara de cachorro).
- **Primeira máscara definitiva:** **Máscara de Cachorro** (substituindo/sucedendo o placeholder atual `M01_PlaceholderSphere`), equipada com rig próprio de 4 bones (`MSK_root` + 3 bones secundários para orelhas e língua).
- **Personagem base (João):** evolução do `Steve` (`Steve_v2`) com malha ajustada e **pelvis elevada em +15%**, mantendo compatibilidade Humanoid/Malbers e um `MaskSocket` calibrado em `R_Head` para receber todas as ~20 máscaras sem retrabalho.

---

## 2. Arquitetura no Unity (Implementado)

### 2.1 Scripts e Assets Principais

| Elemento | Caminho no Projeto | Papel |
|---|---|---|
| **Definição de Máscara** | `Assets/ZonaShow/Scripts/Masks/ZsMaskDefinition.cs` | `ScriptableObject` com ID (`M01`..`M20`), nome, descrição, preço em Níqueis, aliases de chat, `equippedVisualPrefab`, `pickupPrefab`, offsets no `MaskSocket`, `hidePlayerHair` e passivas (`ZsMaskPassiveModifiers`) |
| **Catálogo / Registry** | `Assets/ZonaShow/Scripts/Masks/ZsMaskRegistry.cs` + `Assets/ZonaShow/Data/ZsMaskRegistry.asset` | Resolve IDs normalizados (`1`, `01`, `m1`, `M01`, `mask01`, `mascara1` → `M01`) e aliases (ex.: `cachorro`, `esfera`) |
| **Controlador no Jogador** | `Assets/ZonaShow/Scripts/Masks/ZsPlayerMaskController.cs` | Localiza/cria `MaskSocket` dentro de `R_Head` (`HumanBodyBones.Head`), instancia o visual equipado, desativa colliders do visual, oculta o cabelo (`Styles`) se `hidePlayerHair = true` e aplica/reverte passivas |
| **Item Coletável no Mundo** | `Assets/ZonaShow/Scripts/Masks/ZsMaskPickup.cs` | Pickup coletado por proximidade (`pickupRadius = 1.15 m`) que equipa a máscara automaticamente ao encostar |
| **Assets Placeholder Atuais** | `Assets/ZonaShow/Data/Masks/M01_PlaceholderSphere.asset`, `Assets/ZonaShow/Prefabs/Masks/P_ZS_MASK_PlaceholderSphere_01.prefab`, `P_ZS_MASK_Visual_PlaceholderSphere_01.prefab` | Modelo funcional de referência para cadastrar novas máscaras |

### 2.2 Passivas Suportadas em `ZsMaskPassiveModifiers`

- `maxHealthBonus`: bônus/penalidade fixo na vida máxima (`ZsPlayerCombatStatus`).
- `moveSpeedMultiplier`: multiplicador de velocidade no `MAnimal` (`0.25` a `3.0`).
- `incomingDamageMultiplier`: multiplicador no dano recebido (`0.1` a `5.0`, ex.: `0.8` = `-20%` de dano).
- `detectionRangeMultiplier`: multiplicador no alcance de visão dos inimigos (`0.1` a `3.0`, `< 1` = mais furtivo).

### 2.3 Comandos de Debug no Chat (`ChatManager.cs`)

- `/mask list` — lista todas as máscaras registradas no `ZsMaskRegistry`.
- `/mask <ID|alias>` (ou `/mask spawn <ID>`) — cria o item coletável da máscara na frente do jogador.
- `/mask equip <ID|alias>` — equipa a máscara diretamente na cabeça do jogador.
- `/mask remove` (ou `unequip`, `clear`, `off`) — remove a máscara atual e restaura cabelo e atributos padrão.

---

## 3. Pipeline no Blender — Rig e Weight Groups (Máscara de Cachorro)

### 3.1 Regra de Arquitetura: Rig da Máscara Separado do Rig do João

**Não** adicione os bones da máscara (`MSK_root`, orelhas, língua) dentro da Armature Humanoid do João.

- Cada máscara animada/articulada tem sua **própria Armature independente** (exportada como Skeletal Mesh `SK_ZS_MASK_<Nome>_01.fbx`).
- No Unity, o prefab da máscara é instanciado como filho de `R_Head/MaskSocket`: assim a máscara herda 100% da movimentação da cabeça do João automaticamente, enquanto seus bones internos ficam livres para animações próprias (`Animator` Generic) ou física secundária (jiggle/spring bones) sem poluir o esqueleto do personagem com ~20 conjuntos de bones extras.

### 3.2 Hierarquia de Bones (Exemplo: Máscara de Cachorro)

Posicione o João como referência visual na cena do Blender, mas mantenha a Armature da máscara separada com o **Pivot / Origem `(0, 0, 0)`** no ponto de encaixe da cabeça (`MaskSocket`):

```text
Armature (RIG_ZS_MASK_Dog_01)
└── MSK_root           (cabeça/carcaça rígida da máscara; origem no encaixe)
    ├── MSK_Ear_L      (orelha esquerda — Parent: MSK_root, Keep Offset)
    ├── MSK_Ear_R      (orelha direita — Parent: MSK_root, Keep Offset)
    └── MSK_Tongue     (língua — Parent: MSK_root, Keep Offset)
```

> **Dica de simetria:** no Blender 3+/4+, tanto `_L`/`_R` quanto `.L`/`.R` funcionam para espelhamento de ossos e pesos (*X-Mirror*). Mantenha o padrão consistente em todas as 20 máscaras. Verifique em *Bone Properties* que a opção **Deform** está marcada nos 4 bones acima (e desmarcada em qualquer bone auxiliar/controle que você criar).

### 3.3 Passo a Passo de Vertex Groups (Weight Groups) no Blender

Para máscaras com uma carcaça rígida (`MSK_root`) e poucas partes móveis (orelhas e língua), **evite `With Automatic Weights`** — ele costuma vazar peso das orelhas para o focinho/rosto. Use **`With Empty Groups`** e atribua os pesos diretamente:

1. **Aplicar Transformações antes de vincular:**
   - Selecione a mesh da máscara e a Armature em *Object Mode*.
   - Pressione `Ctrl + A` → **Rotation & Scale** (garante escala `1, 1, 1` e rotação `0, 0, 0`).
2. **Vincular com Grupos Vazios:**
   - Selecione primeiro a **Mesh da máscara**, depois segure `Shift` e clique na **Armature**.
   - Pressione `Ctrl + P` → **Armature Deform → With Empty Groups**.
   - Confira em *Object Data Properties* (ícone de triângulo verde) → **Vertex Groups**: os 4 grupos (`MSK_root`, `MSK_Ear_L`, `MSK_Ear_R`, `MSK_Tongue`) serão criados com o nome exato de cada bone.
3. **Atribuir 100% da carcaça ao `MSK_root`:**
   - Entre em **Edit Mode** (`Tab`) na mesh da máscara.
   - Selecione **todos** os vértices (`A`).
   - Na lista *Vertex Groups*, selecione **`MSK_root`**, defina `Weight = 1.000` e clique em **Assign**.
4. **Atribuir a Orelha Esquerda (`MSK_Ear_L`):**
   - Selecione os vértices da orelha esquerda (se for uma peça/ilha separada, aponte o mouse e pressione `L`).
   - Se a orelha for **peça separada (encaixada)**:
     - Com `MSK_root` selecionado, clique em **Remove**.
     - Selecione `MSK_Ear_L`, `Weight = 1.000` e clique em **Assign**.
   - Se a orelha for **malha contínua (soldada na cabeça)**:
     - No corpo/ponta da orelha: **Remove** de `MSK_root` e **Assign** `1.000` em `MSK_Ear_L`.
     - No *edge loop* da base (dobradiça/junção): atribua **`0.500` em `MSK_root`** e **`0.500` em `MSK_Ear_L`** (ou suavize com *Weight Paint → Blur* mantendo **Auto Normalize** ativado).
5. **Atribuir a Orelha Direita (`MSK_Ear_R`):**
   - Repita exatamente o passo 4 para os vértices da orelha direita usando `MSK_Ear_R`.
6. **Atribuir a Língua (`MSK_Tongue`):**
   - Selecione os vértices da língua.
   - Se a língua for separada/rígida na articulação: **Remove** de `MSK_root` e **Assign** `1.000` em `MSK_Tongue`.
   - Se a raiz da língua precisa ficar fixa dentro da boca e só a ponta balançar: deixe o anel da base com `0.7` `MSK_root` + `0.3` `MSK_Tongue`, o meio com `0.3` `MSK_root` + `0.7` `MSK_Tongue` e a ponta com `1.0` `MSK_Tongue`.
7. **Normalização e Limpeza Obrigatórias (antes de exportar para o Unity):**
   - Mude a mesh para **Weight Paint Mode**.
   - Menu **Weights → Normalize All** (no painel inferior esquerdo, **desmarque `Lock Active`** para normalizar todos os vértices juntos — garante soma exata `1.0` em cada vértice).
   - Menu **Weights → Limit Total** → **`Limit = 4`** (limite padrão de *Skin Weights* do Unity).
   - Menu **Weights → Clean** → `Subset: All Groups`, `Limit: 0.01` (remove resíduos de peso quase zero).
8. **Teste de Sanidade em Pose Mode:**
   - Selecione a Armature → **Pose Mode** (`Ctrl + Tab`).
   - Gire **`MSK_root`**: a máscara inteira (incluindo orelhas e língua) deve acompanhar como um bloco só, sem nenhum vértice esticado ou deixado para trás.
   - Gire **`MSK_Ear_L`**, **`MSK_Ear_R`** e **`MSK_Tongue`** individualmente: apenas a respectiva parte deve se mover, sem puxar o rosto da máscara.
   - Pressione `A` → `Alt + R`, `Alt + G`, `Alt + S` para resetar a pose antes de exportar.

### 3.4 Exportação FBX do Blender

- **Nomenclatura (`Context.md`):**
  - Com rig/bones (ex.: Cachorro): `SK_ZS_MASK_Dog_01.fbx`
  - Sem bones (estática): `SM_ZS_MASK_<Nome>_01.fbx`
  - Material: `M_ZS_MASK_Dog_01.mat`
  - Texturas: `T_ZS_MASK_Dog_01_C.png`, `T_ZS_MASK_Dog_01_N.png`, `T_ZS_MASK_Dog_01_ORM.png`
- **Configurações de exportação FBX:**
  - `Include → Limit to: Selected Objects` (selecione apenas Armature + Mesh da máscara).
  - `Object Types`: `Armature` e `Mesh`.
  - `Transform → Forward: -Z Forward`, `Up: Y Up`, `Apply Scalings: FBX All` (ou o preset já validado no projeto; confira no Unity se o focinho aponta para `+Z`).
  - `Armature`: **marcar `Only Deform Bones`** e **desmarcar `Add Leaf Bones`**.
  - `Bake Animation`: marcar apenas se já houver clipes de animação (ex.: orelhas/língua em idle) feitos no Blender.

---

## 4. Integração de Nova Máscara no Unity (Passo a Passo)

1. **Importar o FBX** em `Assets/ZonaShow/Models/Masks/` (ou pasta equivalente de arte):
   - Aba **Rig → Animation Type:** **`Generic`** (para máscaras com `MSK_root`; para máscaras estáticas `SM_`, use `None`).
   - **Root Node:** `MSK_root` (quando `Generic`).
   - Aba **Materials:** associe os materiais URP (`M_ZS_MASK_<Nome>_01.mat`).
2. **Criar o Prefab Visual Equipado:**
   - Crie `Assets/ZonaShow/Prefabs/Masks/P_ZS_MASK_Visual_<Nome>_01.prefab` contendo o modelo importado (sem colliders sólidos).
   - Se a máscara tiver animação (orelhas/língua) ou componente de física secundária/jiggle, adicione-o neste prefab visual.
3. **Criar o Prefab Coletável no Mundo:**
   - Duplique `P_ZS_MASK_PlaceholderSphere_01.prefab` como `Assets/ZonaShow/Prefabs/Masks/P_ZS_MASK_<Nome>_01.prefab`.
   - Troque o modelo interno dentro da `PickupSphere` pela nova máscara e aponte o campo `maskDefinition` do `ZsMaskPickup` para o novo asset de definição.
4. **Criar o `ZsMaskDefinition`:**
   - Clique direito em `Assets/ZonaShow/Data/Masks/` → **Create → ZonaShow → Masks → Mask Definition** (ex.: `M01_Dog.asset` ou `M02_Dog.asset`).
   - Preencha `number`, `displayName`, `extraAliases` (ex.: `cachorro`, `dog`), `equippedVisualPrefab`, `pickupPrefab`, `hidePlayerHair`, offsets finos do socket e `passives`.
5. **Registrar no `ZsMaskRegistry`:**
   - Adicione o novo `ZsMaskDefinition` na lista `masks` de `Assets/ZonaShow/Data/ZsMaskRegistry.asset`.
6. **Testar em Play Mode:**
   - Abra o chat (`T`) e execute `/mask equip cachorro` ou `/mask M01` para conferir encaixe no `MaskSocket`, ocultação de cabelo, rotação da cabeça e deformação das orelhas/língua.

---

## 5. Personagem João (Steve Ajustado + Pelvis +15%)

Cuidados para que o **João** substitua o `Steve` sem quebrar animações nem o sistema de máscaras:

- **No Blender:**
  - Ao levantar a pelvis em `+15%` e ajustar a malha, atualize o **Rest Pose** dos bones em *Edit Mode* da Armature para acompanhar a nova proporção das pernas/quadril (evita distorção nas animações de corrida/agachar).
  - Preserve os nomes dos bones Humanoid do `Steve_v2` (especialmente `R_Head`) para reutilizar o `AnimatorController` e os estados do `ZsCharacterController` / Malbers via Humanoid Avatar.
- **No Unity:**
  - Configure o FBX do João como **Rig → Humanoid** e valide o mapeamento do Avatar (em especial *Hips*, *Spine*, *Neck* e *Head*).
  - Posicione o filho **`MaskSocket`** dentro de `R_Head` uma única vez no prefab do João: como o `MaskSocket` é filho direto da cabeça, o ajuste de `+15%` na altura da pelvis já é acompanhado automaticamente, e todas as ~20 máscaras encaixarão no mesmo ponto de referência.

---

## 6. Checklist de Evolução (Máscaras)

- [x] Implementar arquitetura base de máscaras no Unity (`ZsMaskDefinition`, `ZsMaskRegistry`, `ZsPlayerMaskController`, `ZsMaskPickup`)
- [x] Implementar comandos de debug de máscaras no chat (`/mask list`, `/mask <ID>`, `/mask equip <ID>`, `/mask remove`)
- [x] Validar acoplamento na cabeça com máscara placeholder (`M01_PlaceholderSphere`)
- [ ] Exportar e configurar o personagem João (Steve com mesh ajustada e pelvis +15%) com `MaskSocket` calibrado em `R_Head`
- [ ] Modelar, rigar (`MSK_root`, `MSK_Ear_L`, `MSK_Ear_R`, `MSK_Tongue`) e importar a primeira máscara real: Máscara de Cachorro (`SK_ZS_MASK_Dog_01`)
- [ ] Configurar animação ou física secundária (jiggle/spring) para orelhas e língua da Máscara de Cachorro
- [ ] Integrar passiva/regra contextual da Máscara de Cachorro (ex.: animais selvagens não fugirem)
- [ ] Produzir e cadastrar o conjunto completo das ~20 máscaras (`M01`–`M20`) no `ZsMaskRegistry`
