# CompanionMod: um grupo de clones do Cavaleiro que luta ao seu lado

[English](README.md) | [中文](README.zh.md) | [Русский](README.ru.md) | **Português (Brasil)** | [日本語](README.ja.md)

Um mod para **Hollow Knight** (Modding API, versão do jogo **1.5.78.11833**). Ele adiciona um Cavaleiro companheiro, ou até **quatro**. Eles seguem você, pulam e lutam ao seu lado, usando os mesmos movimentos que você já desbloqueou no seu save.

Por padrão os companheiros não morrem: os inimigos só conseguem **atordoá-los**, do mesmo jeito que atordoam você (congelam e depois são empurrados para trás). No menu, *Vida dos companheiros* pode mudá-los para **mortais** (veja abaixo). Eles nunca empurram inimigos ou cadáveres com o corpo.

> Somente Hollow Knight. Este não é um mod de Silksong.

---

## Novidades da 1.4.0

> A descrição completa dos recursos abaixo é da versão anterior; a tradução será atualizada aos poucos. A descrição mais recente e completa está no [README em inglês](README.md).

- **Precisa do mod Satchel** (ele desenha o menu). O Lumafly instala junto com o CompanionMod; na instalação manual, instale o Satchel também pelo Lumafly.
- **Menu novo**, com sete páginas: *Companions* (companheiros), *Appearance* (aparência), *Combat* (combate), *Charms* (amuletos), *Controls* (teclas), *Experimental* e *What's new* (novidades). O teclado e o controle conseguem navegar pelo menu. As configurações antigas e os valores salvos continuam iguais.
- **Tecla de teletransporte:** **T** (dá para mudar, e também escolher um botão do controle, nenhum por padrão) leva todos os companheiros vivos até você.
- **Amuletos para cada companheiro:** Quick Slash, Longnail, Mark of Pride, Fragile Strength, Fury of the Fallen, Quick Focus. Um amuleto só funciona enquanto você o tiver; não há limite de espaços.
- **Página de aparência em duas colunas:** skins dos companheiros à esquerda, máscaras da barra de vida à direita, com imagens pequenas de prévia.
- **Controles deslizantes:** dano dos companheiros (de 25% a 500%), vida dos inimigos (de 100% a 1000%), tempo de cura total (de 1 a 60 segundos, padrão 7).
- **Aparo perfeito:** nova opção em "Aparo dos companheiros": *Perfect*: todo golpe inimigo que acertaria é aparado.
- **A máscara padrão da barra de vida é a do próprio Hollow Knight** (lida da interface do jogo). As máscaras de Cervo, Alce, Besouro, Rinoceronte e Vespa continuam disponíveis; cópias em PNG delas são salvas em `Mods/CompanionMod/masks/` para você desenhar a sua.
- **Página Experimental**, para o que ainda não está pronto. Por enquanto tem o **Regret**, um duelista original com sabre (sprites feitos à mão). Ele vem **desligado**; pode ser refeito, mudado ou removido depois, e pode dar problemas.
- **Página What's new:** a lista de todas as versões, da 1.0.0 até esta, com o estado de cada uma.

---

## O que ele faz

**Visual e som**
- Usa as animações, sprites e efeitos sonoros do próprio Cavaleiro, clonados do Cavaleiro em jogo.
- Cada companheiro pode usar sua própria skin, diferente da sua e das dos outros (veja *Skins* abaixo).

**Um grupo de até quatro**
- Quatro vagas de grupo no menu. Cada vaga fica desligada, é um clone do Cavaleiro (com skin própria) ou **Hornet**, a Hornet do próprio Hollow Knight, com seus sprites, efeitos e voz. Ela tem um conjunto próprio de golpes, em vez do baseado no save: investida no chão e no ar, pulo na parede, arremesso de agulha, giro e mergulho com esfera, estocada em investida. Ela é mais rápida e esquiva muito mais (sem skins para ela). A vaga 1 vem ligada por padrão.
- **Barra de vida do companheiro** (menu): escolha o estilo de máscara da barra de vida de cada companheiro (companheiros mortais): Cervo, Alce, Besouro, Rinoceronte, Vespa, ou *Padrão* para a máscara da própria vaga. **Suas próprias máscaras:** coloque uma imagem PNG de uma máscara em `Mods/CompanionMod/masks/` (a pasta é criada na primeira vez que o jogo inicia com o mod) e ela aparece na mesma lista de escolha, por exemplo um rosto da Hornet para a Hornet. A imagem é a máscara cheia; a máscara vazia é criada a partir dela, ou salve-a ao lado como `<nome>_empty.png` (do mesmo tamanho). Fundo transparente ou branco liso funcionam, e qualquer tamanho é ajustado.
- **Hornet extra** (menu): ative e a Hornet entra como quinta companheira, além das quatro vagas, com o seu próprio estilo de máscara.
- O primeiro companheiro fica mais perto de você e os outros um pouco mais atrás, para não se amontoarem no mesmo ponto.
- Em combate eles se espalham e escolhem inimigos diferentes quando podem. Contra um chefe, todos vão para cima dele.

**Segue você**
- Anda, corre e pula atrás de você, passa por pequenos obstáculos e buracos, e espera por você em portas e entradas de salas.
- Acompanha a sua velocidade: a caminhada lenta em Dirtmouth e a corrida mais rápida com Sprintmaster (e Sprintmaster + Dashmaster). Dá para desligar isso no menu.
- **Segue os seus passos.** O mod memoriza o caminho que você faz. Quando você pula, dá um pulo duplo, usa a investida ou se agarra a uma parede e pula dela, os companheiros fazem os mesmos movimentos nos mesmos lugares, e assim passam pelas mesmas plataformas, inclusive subidas com pulo na parede.
- **Acha um caminho até você.** Se você está em outro nível, ou o seu caminho não pode ser seguido, ele planeja uma rota pelos pisos da sala: andar, descer, cair de bordas, pular e dar pulo duplo entre plataformas e escalar paredes com pulos na parede (com Mantis Claw). Se não houver rota, ou se ele travar, ele se teletransporta até você.

**Luta com você**
- Ataca os inimigos perto de você com o ferrão: golpes para os lados, para cima e para baixo, alternando como o Cavaleiro.
- **Pogo**: um golpe para baixo o faz quicar em inimigos, espinhos (com a faísca do golpe) e cogumelos saltitantes.
- **Somente habilidades que você desbloqueou**, lidas ao vivo do seu save: investidas do Mothwing Cloak e do Shade Cloak, agarrar e pular na parede (Mantis Claw), pulo duplo (Monarch Wings), Crystal Heart, as três artes do ferrão (Cyclone Slash, Great Slash, Dash Slash) e os feitiços no seu nível atual (Vengeful Spirit ou Shade Soul, Desolate Dive ou Descending Dark, Howling Wraiths ou Abyss Shriek).
- Não usa efeitos de amuletos, exceto o ajuste de velocidade acima.
- **Crystal Heart**: ao explorar, os companheiros só o usam quando você usa (copiam sua investida e param onde a sua terminou). Contra um chefe eles o usam livremente.
- **Chefes**: quando há um chefe na sala (um inimigo com muita vida, um inimigo de arena do Godhome, um com nome de chefe ou um em sala de chefe; vale a maior vida já vista, então um chefe machucado continua sendo chefe), o companheiro luta contra ele por conta própria, em vez de ficar ao seu lado. Inimigos comuns continuam sendo tratados perto de você.
- Os golpes deles não dão alma a você e não o empurram.

**Configurações no jogo** (*Options → Mods → CompanionMod*)

| Configuração | Opções |
|---|---|
| Dano dos companheiros | 25%, 50%, 75%, 100%, 150%, 200%, 300% |
| Vida dos inimigos | 100%, 150%, 200%, 300%, 500% (os inimigos sofrem menos dano de todos; as fases dos chefes não são afetadas) |
| Velocidade dos companheiros | Igual ao jogador / Velocidade base |
| Aparar dos companheiros | Desl. / Raro / Normal / Frequente: com que frequência os companheiros levantam a guarda contra um ataque. Uma guarda pode não receber golpe nenhum, um, dois ou um combo inteiro; cada aparada é respondida com uma contra-estocada de dano dobrado. |
| Vida dos companheiros | Imortais (só atordoados) / Mortais: tantas máscaras quanto você, golpes inimigos custam máscaras, eles desviam dos ataques, recuam da luta e se curam quando é seguro (um foco restaura todas as máscaras em cerca de 7 segundos, uma máscara a cada meio segundo), morrem em zero e voltam quando você descansa em um banco |
| Companheiro 1 a 4 | Desligado, ou clone do Cavaleiro / Hornet. As mudanças valem ao despausar. |
| Skin do companheiro 1 a 4 | Como o jogador, ou qualquer skin da pasta de skins do Custom Knight |
| Barra de vida do companheiro 1 a 4 | Estilo da máscara: Padrão, Cervo, Alce, Besouro, Rinoceronte, Vespa ou os seus PNGs da pasta masks |
| Hornet extra | Desl. / Lig.: a Hornet entra como quinta companheira |

---

## Requisitos

- Hollow Knight 1.5.78.11833 com a Modding API (o Lumafly instala).
- **Satchel** (desenha o menu). O Lumafly instala para você; na instalação manual, adicione-o também pelo Lumafly.
- **O Custom Knight é opcional, mas é necessário para dar ao companheiro uma skin própria.** Sem ele, o companheiro usa a mesma skin que você e o menu de skin só oferece *Como o jogador*. Todo o resto funciona sem ele.

---

## Instalação

**Pelo Lumafly:** procure por *CompanionMod* e clique em instalar.

**Manualmente:**
1. Instale a Modding API do Hollow Knight (o mais fácil é pelo [Lumafly](https://themulhima.github.io/Lumafly)).
2. Baixe o `CompanionMod.zip` na página de [Releases](../../releases).
3. Descompacte em `Hollow Knight\hollow_knight_Data\Managed\Mods\CompanionMod\` de modo que o `CompanionMod.dll` fique dentro dessa pasta.
4. Inicie o jogo. A versão aparece na lista de mods do menu principal.

### Skins (precisa do mod Custom Knight)
Instale primeiro o mod **Custom Knight** (ele está no Lumafly). Coloque as pastas de skins em
`Hollow Knight\hollow_knight_Data\Managed\Mods\Custom Knight\Skins\` (cada pasta precisa de um `Knight.png`) e escolha uma em *Skin do companheiro 1* (e 2, 3 e 4 para os outros). O corpo do companheiro, os efeitos do Crystal Heart e os feitiços do vazio usam a skin. Bolas de fogo, Desolate Dive e o mergulho ainda mantêm o visual original.

---

## Idiomas

O menu segue o idioma do jogo. **Inglês**, **chinês simplificado**, **russo**, **português do Brasil** e **japonês** já vêm incluídos. Para outro idioma, abra o menu uma vez e copie `Mods\CompanionMod\lang\template.txt` para um arquivo com o código do idioma do jogo (por exemplo `fr.txt`, `de.txt`), mude o texto depois de cada ` = ` e salve em UTF-8. Um arquivo nessa pasta também substitui uma tradução incluída. Traduções são bem-vindas como pull request ou issue.

---

## Limitações conhecidas

- Os companheiros mostram as partículas de foco do Cavaleiro ao se curar e as penas das asas ao dar pulo duplo. Elas são encontradas pelo nome no seu Cavaleiro; se uma versão do jogo as nomear de outro jeito, elas simplesmente não aparecem (`player-effects.txt` lista o que foi encontrado).
- **A luta contra a Radiance** tem tratamento próprio: os companheiros notam inimigos bem acima e bem abaixo deles, desviam um pouco mais cedo e de todas as direções, param nas bordas das plataformas em vez de andar ou investir para fora, e são trazidos de volta até você se caírem. Antes da luta eles assumem a mesma postura do seu Cavaleiro e a mantêm até a luta começar (só os clones do Cavaleiro). Outras arenas sem chão ainda não estão cobertas, e em todos os outros lugares vale a detecção antiga. Um companheiro que cai sem ter onde pousar é trazido de volta em qualquer sala.
- Companheiros imortais não têm vida e não recuam. Os companheiros só esquivam e aparam ataques de vez em quando, ignoram espinhos, ácido e outros perigos, e se curam de graça (sem alma).
- Os efeitos e sons da Hornet vêm da luta contra ela no jogo e podem não combinar perfeitamente com cada movimento. Ela não pode usar skins.
- No menu do mod, mover com as setas pode voltar para uma linha onde o ponteiro do mouse está parado (o jogo seleciona a linha sob o ponteiro, e a lista rola por baixo dele). Tire o ponteiro da lista ou use o mouse.
- As rotas de escalada de parede do localizador de caminhos são novas e menos testadas que andar e pular. Quando uma rota falha, o companheiro se teletransporta até você.
- Quatro companheiros usam mais processamento. Se o jogo ficar lento, use menos.
- O Dream Nail não é usado.
- Somente para um jogador. Não foi testado com HKMP nem com mods de randomizer, e outros mods que mudam os controles do Cavaleiro podem confundi-lo.
- Testado na versão Steam 1.5.78.11833 com a Modding API 77.

Se algo der errado, abra uma issue e anexe o arquivo `ModLog.txt` de
`%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\`. O mod escreve ali o que está fazendo (alvos, busca de rota, skins).

---

## Compilar a partir do código-fonte

Você precisa do .NET SDK e de uma instalação do Hollow Knight com a Modding API.

```
git clone https://github.com/Codingdell/HollowKnight.CompanionMod
cd HollowKnight.CompanionMod
dotnet build -c Release -p:HollowKnightDir="D:\SteamLibrary\steamapps\common\Hollow Knight"
```

A compilação copia o `CompanionMod.dll` para a pasta `Mods\CompanionMod` do jogo quando ela existe. As DLLs do próprio jogo só são referenciadas e nunca fazem parte deste repositório. A estrutura do código está descrita no [README em inglês](README.md).

---

## Créditos e licença

Licença MIT, veja `LICENSE`. Hollow Knight pertence à Team Cherry; este mod de fã não é afiliado a eles. As skins são obra dos próprios artistas e não fazem parte deste repositório.

---

*Este README em português foi traduzido com ajuda de IA; os nomes das habilidades foram mantidos em inglês, como no jogo. Pode haver imprecisões, e correções são bem-vindas.*
