# STSPlugin — Plan de refonte de l'interface

Refonte des fenêtres de STSPlugin d'après la maquette validée le 26/12/2026, avec les corrections nécessaires pour que l'interface ne mente pas.

- **Décide :** Vivien. **Code :** Mistral. **Relit :** Claude, après chaque lot.
- **Base lue :** `develop` au commit `b2d7906`, Dalamud API 15, `Dalamud.NET.Sdk/15.0.0`, .NET 10.
- **Maquette :** « Maquette STSPlugin ». Les codes A1 à C8 de ce plan sont les noms de ses écrans. Tout ce qu'il faut pour coder est écrit ici ; en cas d'écart entre l'image et ce texte, **ce texte gagne**.

---

## 0. Consignes pour Mistral

1. Lire `CLAUDE.md` avant de commencer, surtout « Pièges connus » et « Pièges ImGui ».
2. Faire **un seul lot à la fois**, dans l'ordre, puis s'arrêter et rendre le rapport (§ 6).
3. Ne pas lancer git. Vivien gère branches, commits et push.
4. Ne modifier que `STSPlugin/`, `STSPlugin.Tests/` et les fichiers que le lot nomme. Ne pas toucher à `SceneLog*/`, ni le référencer : on s'en inspire, on ne le partage pas.
5. Ne pas inventer d'API Dalamud. Si un membre n'est ni dans ce plan ni dans le dépôt, vérifier dans les sources de Dalamud ; sinon, le signaler dans le rapport.
6. Si une règle de ce plan semble fausse ou impossible, **s'arrêter et le dire** plutôt que de la contourner.
7. xmldoc en français sur tous les membres publics. xUnit + FluentAssertions, fakes écrits à la main.
8. Ne jamais lire, écrire ni exécuter quoi que ce soit hors du dépôt sans demander à Vivien.
9. Compiler en **Debug** : un build Release modifie `repo.json`.
10. Travailler en **TDD**, selon les règles ci-dessous.

### TDD

S'applique à tout ce qui est testable : `STS.Domain`, `STS.Domain.Dice`, `Presentation/`, `RemoteCharacterRepository`, règles d'équipement, origine des données.

1. **Rouge.** Écrire un test pour un seul comportement, le lancer et le voir échouer **pour la bonne raison** : une assertion fausse ou un `NotImplementedException`, jamais une erreur de compilation. Si le type n'existe pas encore, créer d'abord sa signature avec `throw new NotImplementedException()`.
2. **Vert.** Écrire le minimum de code qui le fait passer.
3. **Nettoyage.** Remanier, tests au vert, puis passer au comportement suivant.

- Ne pas écrire tous les tests d'un lot d'un coup, ni le code avant son test.
- **Correction d'un bug :** commencer par un test qui le reproduit.
- **Code déplacé sans changement** (`RerollRules`, `EquipTraitRules`, `EquipAbilityRules`, `RollMessage`, `DiscordSheetFormatter`) : écrire d'abord des tests qui figent le comportement actuel. Ils sont verts avant le déplacement et le restent après. Si le code n'est pas appelable en test, l'extraire tel quel, sans rien réécrire, puis le figer aussitôt.
- Ne jamais modifier ni affaiblir un test pour le faire passer. S'il est faux, le dire dans le rapport.
- **Hors TDD :** les vues ImGui et le branchement à Dalamud, vérifiés en jeu. Toute condition ou tout calcul qui apparaît dans une vue doit partir dans `Presentation/`, avec son test.

---

## 1. Périmètre

### Inclus

- Toutes les fenêtres : principale, fiche, raccourcis, réglages, confirmations.
- Les corrections du § 3, qui ne changent aucune règle du jeu.

### Exclu : ne pas corriger, même en passant

Les règles ont évolué et seront revues à part.

- Malus des trois Spécialistes, jamais appliqués (contextes comme `attaque_non_distance` absents des actions).
- Rerolls contextuels des traits d'origine, calculés mais jamais accordés.
- Second set d'Avantage et de Désavantage tiré par le plugin en mode `/random`.
- Reroll en mode interne qui perd le palier 8 d'une arme non maîtrisée.
- Trait Vagabond sans effet : le moteur ignore `BonusPalier`, le palier ne baisse pas au reroll (figé par `Trait_BonusPalier_ComportementActuelIgnore`).
- Tout changement de `data.json`.

L'interface **affiche ce que le moteur rend**. Elle ne recalcule et ne réécrit aucune règle.

### Décisions prises

- L'historique a son propre onglet.
- Les joueurs peuvent toujours modifier leur rang, leur réputation, leurs points et leurs certifications.
- Un changement de job **ne retire rien** : les traits et compétences d'un autre job sont signalés, pas supprimés.
- Le moteur de dés sort de `STS.Domain` vers `STS.Domain.Dice`, à règles identiques (lot 1 bis). Les règles d'équipement n'y vont pas : elles concernent la fiche.

---

## 2. Architecture

Rester simple : pas de view models ni de nouveau conteneur. Les fenêtres continuent de recevoir `Plugin`, car il réassigne ses use cases au changement de mode. Toujours lire `plugin.XxxUseCase` au moment de l'appel ; ne jamais le garder dans un champ.

```
STSPlugin/
├── Presentation/        Logique pure, SANS type ImGui ni Dalamud → testée
│   ├── DiceCardModel.cs          contenu de la zone de résultat
│   ├── CharacterDraft.cs         brouillon de l'onglet Aperçu
│   ├── CharacterEditor.cs        modifications sur copie, erreurs, occupation
│   ├── CharacterCopier.cs        copie profonde d'une fiche
│   ├── JobCompatibility.cs       traits et compétences d'un autre job
│   ├── QuickbarSelection.cs      cases cochées des actions
│   ├── RandomRollReader.cs       lecture de son propre /random
│   ├── RollTimeout.cs            attente du /random
│   ├── SessionResetGuard.cs      quand remettre les rerolls à zéro
│   ├── RollMessage.cs            texte du résultat pour le chat
│   ├── DiscordSheetFormatter.cs  export Discord de la fiche
│   └── TextSearch.cs             recherche sans accents ni casse
└── Windows/
    ├── Ui/              UiColors, UiTheme, StsWindow, Widgets
    ├── Main/            DiceTab, HistoryTab, CharactersTab
    ├── Sheet/           SheetWindow, SheetHeader, OverviewTab, TraitsTab, AbilitiesTab, InventoryTab
    └── MainWindow, QuickbarWindow, ActionsWindow, ConfigWindow
```

Règles pour toutes les vues :

- Aucun `await`, aucune I/O, aucun `Task.Run` dans une vue. Les modifications de fiche passent par `CharacterEditor` ; les autres opérations de fond par une méthode de `Plugin`.
- Un bouton dont l'opération est en cours est désactivé.
- Toute erreur est affichée dans la fenêtre concernée.
- `TextUnformatted` pour tout texte venant d'un joueur ou des données (noms, histoires, descriptions).
- Pas de `BeginTabBar`, pas d'emoji ni de `●`, `○`, `★`, `✎`, `✕`, `✓`, `⏱`, `⚠` dans les libellés. Icônes FontAwesome ou formes dessinées.
- Une popup s'ouvre au même niveau d'identifiants que son `BeginPopupModal` : poser un drapeau, puis appeler `OpenPopup` et dessiner la popup en fin de fenêtre.
- `ImGui.PushID(id)` autour de chaque ligne de liste.
- Le résultat de `BeginChild` ne dispense jamais d'appeler `EndChild`.

---

## 3. Corrections de fond

### 3.1 Moteur, ajouts seulement

Écrits dans `STS.Domain` au lot 1, déplacés dans `STS.Domain.Dice` au lot 1 bis.

| Ajout | Contenu |
|---|---|
| `RerollRules.Total(Rank rank, IEnumerable<Trait> traits)` | rerolls du rang + effets `BonusRerolls` sans contexte. Le calcul de `PermanentBonusRerolls` y est déplacé ; `StsEngine` l'utilise. Résultats inchangés. |
| `StsEngine.RerollsTotal` | `RerollRules.Total` du rang et des traits courants |
| `StsEngine.BasePalier` | palier du rang et du modificateur, **sans** `PalierOverride` |
| `RollResult.Mode` | mode réellement appliqué au jet. Paramètre **facultatif en dernier**, `RollMode.Normal` par défaut. |
| `StsEngine.CancelPendingRoll()` | sans effet si l'état n'est pas `WaitingDice`. Sinon : retour à `Idle`, vidage des champs `_pending…`. Jet en attente : `PalierOverride` à null. **Reroll en attente : `RerollsUsed` diminué de 1 et `PalierOverride` conservé**, sinon le reroll relancé perdrait le palier 8 d'une arme non maîtrisée. |

Attention : `BeginReroll` consomme le reroll **avant** la réponse. Sans `CancelPendingRoll`, une réponse perdue coûte un reroll.

### 3.2 `/random`

- Dans `OnChatMessage`, n'accepter que `message.SourceKind == XivChatRelationKind.LocalPlayer`, en plus des tests actuels. Aujourd'hui, le `/random` d'un autre joueur est pris comme le sien.
- Remplacer le nombre `74` par `XivChatType.RandomNumber`.
- Retirer des logs l'expéditeur et le texte des messages ; `OnChatMessageUnhandled` ne sert qu'à loguer : le supprimer avec son abonnement.
- Se désabonner de `ChatGui.ChatMessage` dans `Dispose`. Ce n'est pas fait aujourd'hui.
- `RollTimeout` (pur, `TimeProvider` injecté) : démarre au jet, expire après **5 secondes**. `DrawUi` le vérifie, appelle `CancelPendingRoll()` et garde un drapeau « pas de réponse », effacé au jet suivant. `DrawUi` tourne même fenêtre fermée.
- `StartRoll` et `StartReroll` ne font rien si l'état est déjà `WaitingDice`.
- **Jet sans réponse :** bloquer le reroll jusqu'au prochain résultat, bouton et `/sts reroll` compris, avec « Relancez d'abord l'action. » Sinon le reroll porterait sur le jet d'avant, dont le palier forcé a déjà été effacé. Un **reroll** sans réponse reste relançable. `RollTimeout` retient lequel des deux a expiré ; un nouvel event lève aussi le blocage.

### 3.3 Écritures vers le site

`RemoteCharacterRepository` :

- Vérifier le statut du `PUT` et du `DELETE`, et lever `InvalidOperationException` avec un message lisible.
- Partager l'extraction du motif dans une classe interne `ApiErrors` (déplacer `ExtractErrorMessage` de `RemoteCharacterImageStorage`). Formats reçus : `{"error":"…"}`, chaîne JSON seule (le 409 de création), corps vide.
- Corps vide : 401 « Connexion expirée. Reconnectez-vous dans les réglages. », 403 « Vous n'avez pas le droit de modifier cette fiche. », 404 « Fiche introuvable sur le site. », sinon « Erreur du site (code N). »
- Motif reçu : l'afficher **seul**, sans préfixe « Erreur API ». Corps qui n'est ni un objet avec une chaîne `error`, ni une chaîne JSON : ne jamais l'afficher, traiter comme un corps vide. Nginx renvoie une page HTML quand l'API est arrêtée.
- Site injoignable (`HttpRequestException`) ou délai dépassé (`TaskCanceledException`) : « Site injoignable. Réessayez dans un moment. »
- `HttpClient` statique partagé et jeton posé sur chaque `HttpRequestMessage`, comme `RemoteCharacterImageStorage`. Constructeur interne acceptant un `HttpClient` pour les tests, avec `InternalsVisibleTo` si besoin. `SaveAsync` et `DeleteAsync` sans jeton : erreur claire, pas d'appel.
- `Plugin.Log` est nul dans les tests : ne pas l'utiliser dans `SaveAsync` ni `DeleteAsync`.

### 3.4 `CharacterEditor` : modifier une copie, puis remplacer

Aujourd'hui, les use cases modifient la fiche affichée avant de l'enregistrer, depuis un autre fil que le dessin. Si l'enregistrement échoue, l'écran montre une modification perdue.

```csharp
/// Une seule modification à la fois. Aucune dépendance Dalamud.
public sealed class CharacterEditor(CharacterStore store, Action<Action> runOnMainThread)
{
    public bool IsBusy { get; }
    public Guid? ErrorCharacterId { get; }
    public string? Error { get; }

    /// operation reçoit la copie et rend null, ou un motif de refus à afficher.
    public bool TryRun(Guid characterId, Func<Character, Task<string?>> operation);
    public void ClearError();
}
```

1. Lire la fiche dans le store, la copier avec `CharacterCopier` (aller-retour JSON).
2. Exécuter `operation(copie)` en arrière-plan.
3. Succès : `store.Replace(copie)` sur le fil du jeu. Refus ou exception : la fiche affichée ne change pas, `Error` est rempli.
4. `IsBusy` repasse à faux sur le fil du jeu, dans tous les cas. Une opération acceptée efface l'erreur précédente. `TryRun` rend faux si une opération est en cours ou si la fiche est absente.

Passer `action => Framework.RunOnTick(action)` pour `runOnMainThread`. **Vérifier la surcharge exacte de `RunOnTick`.**

### 3.5 Store et fenêtres

- `SheetWindow` ne garde que l'**identifiant** et relit la fiche dans `CharacterStore.All` à chaque image. `UpdateCharacter` et `RefreshCharacterWindows`, qui n'est jamais appelée, disparaissent au lot 11.
- Fiche absente du store : la fenêtre se ferme et son brouillon est abandonné.
- `StoreUpdatingGetAllCharactersUseCase` s'exécute en arrière-plan : les abonnés de `CharacterStore` dans `Plugin` renvoient leur travail sur le fil du jeu.
- Quand l'`ImageUrl` d'une fiche change entre deux listes, appeler `CharacterImages.Invalidate(id)`.
- **Piège, rerolls rendus :** `OnActiveChanged` → `RefreshEquippedTraits` → `Engine.ChangeRank`, qui **remet la session à zéro**. Une synchronisation rend donc les rerolls et efface le jet ; avec `Replace`, équiper un objet ferait pareil. N'appeler `ChangeRank` que si l'identifiant du personnage actif **ou** son rang a changé depuis le dernier appel, **ou** si le rang du moteur diffère de celui de la fiche. `SetEquippedTraits` reste appelé à chaque fois. Quand la session est remise à zéro, appeler aussi `_rollTimeout.Reset()` : sinon « Pas de réponse au /random. » reste affiché pour le nouveau personnage.
- Suppression de la fiche active : appeler `SetActiveCharacter.Execute(null)` après une suppression réussie.

### 3.6 Règles d'équipement consultables

Les boutons grisés doivent donner la même raison que le use case. Extraire les contrôles **sans les changer** dans `EquipTraitRules.Check(character, trait, traitRepository)` et `EquipAbilityRules.Check(character, ability, targetLevel)`, qui rendent `EquipTraitResult` et `EquipAbilityResult`. Les use cases les appellent.

| Résultat | Texte |
|---|---|
| `NoSlotAvailable` | Tous les emplacements sont pris. |
| `JobMismatch` | Réservé à un autre job. |
| `ExclusivityConflict` | Incompatible avec {nom du trait équipé}. |
| `NotEnoughPoints` | Il manque {n} point(s). |
| `RankTooLow` | Rang insuffisant. |
| `PreviousLevelRequired` | Il faut d'abord le niveau {n}. |
| `LevelCapReached` | Limite de compétences de ce niveau atteinte pour votre rang. |
| `TraitNotFound`, `AbilityNotFound` | Introuvable dans les règles chargées. |

---

## 4. Thème et composants

### Couleurs

| Rôle | Hex | Usage |
|---|---|---|
| Fond de fenêtre | `161D29` | `WindowBg`, `PopupBg` |
| Barre de titre | `1C2535` | `TitleBg`, `TitleBgActive`, `TitleBgCollapsed` |
| Carte | `202D3F` | zones de résultat et de personnage |
| Champ | `0F151F` | `FrameBg` |
| Bouton | `2B3C52` | survol `38506B`, actif `415870` |
| Bouton désactivé | `253449` | texte `8FAAC3`, sans `BeginDisabled` qui l'assombrirait encore |
| Bouton principal, choix actif | `1F6E73` | texte blanc ; survol `288187`, actif `195A5E` |
| Bouton destructeur | `9B2C31` | texte blanc ; survol `B43A40`, actif `7E2226` |
| Trait | `33465A` | `Border`, `Separator` |
| Bord de champ, dé raté | `415870` | |
| Texte | `E8F0F8` | |
| Libellé | `A8C2D8` | titres de section, libellés, onglets inactifs |
| Texte discret | `8FAAC3` | aides, valeurs secondaires |
| Accent | `4EC3C4` | trait d'onglet, coches, jauges |
| Succès | `5FD6AE` | 2 réussites et plus, actif, maîtrisée |
| Dé réussi | fond `1B5B4B`, bord `5FD6AE`, chiffre blanc | |
| Attention | `E8A94A` | attente, certifié, limite d'usage, incompatibilité |
| Erreur | `FF9095` | erreurs, 0 réussite, texte « Supprimer » |

### Mesures, avant mise à l'échelle

- `WindowPadding` 16 × 12, `ItemSpacing` 8 × 8, `FramePadding` 10 × 6, arrondi 4. Bouton : 32 de haut.
- Une seule taille de texte, celle de Dalamud, sauf les chiffres des dés et le nombre de réussites : police dédiée créée une fois avec `UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(-1.75f)))`, utilisée par `using (handle.Push())`, libérée au `Dispose` du plugin. Ne pas utiliser `SetWindowFontScale`, qui rend flou.
- `Window` applique déjà `GlobalScale` à `Size` et `SizeConstraints`. Ne multiplier que les dimensions utilisées dans `Draw()`.

### `StsWindow`, base commune

- `PreDraw` pousse les couleurs de fenêtre et de barre de titre et `WindowPadding` ; `PostDraw` les retire. Pousser `WindowBg` dans `Draw` n'a aucun effet.
- `Draw` pousse le reste, appelle `DrawContent()`, puis retire dans un `finally`.
- Dalamud ajoute son propre bouton dans la barre de titre : ne pas chercher à le retirer.

### `Widgets`

| Composant | Détail |
|---|---|
| Onglets | boutons transparents, trait accent de 3 px sous l'actif. Voir `SceneLog/Windows/MainWindow.cs`. |
| Bouton principal, discret (fond transparent), destructeur, désactivé avec raison en infobulle | |
| Choix segmenté | boutons de même largeur, l'actif en principal |
| Compteur | `−`, valeur centrée de largeur fixe, `+` ; bouton désactivé à la limite |
| Case à cocher et bouton radio | 20 px, coche ou point accent |
| Dé | carré de 56, chiffre centré, réussi ou raté |
| Jauge de niveau | un segment de 14 × 8 par niveau, plein ou vide, bord accent ; infobulle « Niveau 2 sur 3 » |
| Ligne d'élément | nom + étiquettes, description en retour à la ligne, boutons à droite. Réserver la largeur des boutons avant de couper le texte. |
| Portrait | texture au ratio préservé, sinon icône `User` centrée sur fond `2B3C52` |
| Certifié | icône `Star` en couleur attention, suivie de « Certifié » |

---

## 5. Écrans

### A. Fenêtre principale

`480 × 800` par défaut (`FirstUseEver`), minimum `420 × 480`, maximum `800 × 1400`. Le contenu défile : retirer `NoScrollbar` et `NoScrollWithMouse`. Barre de titre : icône `ThLarge` (« Barre de raccourcis ») et `Cog` (« Réglages »), via `TitleBarButtons`. Onglets : **Dés**, **Historique**, **Personnages**.

#### A1 à A3 · Dés, de haut en bas

1. **Personnage actif :** portrait 48, nom, « {Rang}, {Job} » (« sans job » si aucun), bouton « Ouvrir la fiche ».
2. **Zone de résultat :** carte de **222 de haut dans tous les états**, pour que les boutons ne bougent pas. Contenu donné par `DiceCardModel` :

| État | Titre | Dés | À droite des dés | Dessous |
|---|---|---|---|---|
| Repos | Prêt à lancer | `–` | Choisissez une action ou un jet libre. | |
| Attente | nom de l'action, ou « Jet libre » | `?` | « En attente du /random » (attention), « Sans réponse après 5 s, vous pourrez relancer. » | |
| Sans réponse | idem | `?` | « Pas de réponse au /random. » (attention), « Relancez l'action. » | |
| Résultat | idem | valeurs | « 4 réussites » en grand | voir ci-dessous |

   - En haut à droite : « Palier N+ ». C'est `result.Palier` s'il y a un résultat, sinon `EffectivePalier`.
   - Le 10 s'affiche `0`. Un dé est réussi si sa valeur est supérieure ou égale au palier.
   - Nombre : « Aucune réussite » en erreur, « 1 réussite » en texte normal, « N réussites » en succès dès 2.
   - Ligne 1, seulement si un trait a joué : « 2 aux dés, +2 par les traits » ; malus : « −1 par les traits ».
   - Ligne 2 : noms des traits, coupés sur une ligne avec la liste complète en infobulle.
   - Ligne 3, si `Rejected` existe : « Avantage, set écarté : 2 · 4 · 6 (1 réussite) », ou « Désavantage, … ». Si `TraitEffects.ForcedMode` est rempli : « Avantage imposé par un trait, set écarté : … ». Utiliser `result.Mode`, jamais `Engine.Mode`, et ne plus écrire « meilleur set retenu ».
   - En bas : « Reroll des 3 dés (2 sur 3) », avec `RerollsLeft` et `RerollsTotal`. Principal s'il y a un résultat et un reroll restant, sinon désactivé.
3. **Mode :** Normal, Avantage, Désavantage.
4. **Modif MJ :** compteur de −3 à +3. À droite : « de −3 à +3 » si 0, sinon « Palier {rang} → {BasePalier}+ ».
5. **Mes actions :** « Choisir… » ouvre C2. Boutons sur deux colonnes, liste de `GetActionsForCharacter.Execute`, nom trop long coupé avec infobulle. Un clic lance le jet.
6. « Jet libre, sans action », bouton principal.
7. **Pied :** « Rerolls : 3 sur 3 » et « Nouvel event… », qui ouvre C5.

Pendant l'attente, actions, jet libre, reroll et nouvel event sont désactivés.

#### A4 · Historique

Tableau de `Engine.History` : Action (« Jet libre » si null), Dés, Palier, Réussites à droite, mêmes couleurs que le résultat. Dessous : « Les 8 derniers jets sont gardés jusqu'à la fermeture du jeu. » Vide : « Aucun jet pour l'instant. »

#### A5 · Personnages

- **État :** « Connecté : {nom} » avec un point succès, ou « Fiches de ce PC ». Bouton « Synchroniser », ou « Recharger » en local ; désactivé pendant l'opération et tant que `CharacterEditor.IsBusy` ; échec affiché dessous.
- **Une carte par fiche :** portrait 48, nom, « {Rang}, {Job} ». À droite : « Actif » avec un point succès, ou bouton principal « Jouer ». Dessous : « Ouvrir la fiche », « Ne plus jouer » (actif seulement), « Supprimer… » en erreur, qui ouvre C4.
- **Nouveau personnage :** champ et « Créer », désactivé si vide. Le nom n'est effacé **qu'après un succès**. L'erreur du site s'affiche telle quelle, limite de fiches comprise.
- `_selectedId` et le double-clic disparaissent.

#### C6 · Aucun personnage actif (onglet Dés)

« Aucun personnage actif », « Le palier, les rerolls et les traits viennent de votre fiche. Choisissez qui vous jouez. », bouton « Choisir un personnage » vers l'onglet Personnages.

### B. Fiche

`640 × 780`, minimum `560 × 420`, maximum `1000 × 1400`. Titre : « {Nom} — Fiche STS » avec un identifiant ImGui stable (`###sheet_{id}`), pour garder position et état après un renommage.

**En-tête :** portrait 96, nom, « {Race}, {Job} », « Copier pour Discord », « Modifier » ou « Terminer ». Puis Rang, Palier (celui du rang), Rerolls (`RerollRules.Total` avec les traits équipés et d'origine), Réputation « Reconnu (+6) » : erreur si négative, succès à partir de 6. Erreur du `CharacterEditor` pour cette fiche : affichée sous l'en-tête, avec « Fermer ».

**Onglets :** Aperçu, Traits, Compétences, Inventaire. « Modifier » vaut pour les quatre. En lecture, aucun bouton d'ajout ni de retrait.

#### Deux façons d'enregistrer

- **Aperçu : brouillon.** Rien n'est écrit avant « Enregistrer ».
- **Certifications, traits, compétences, inventaire, portrait : au clic**, par `CharacterEditor`.
- « Terminer » est désactivé tant que le brouillon a des modifications, avec l'infobulle « Enregistrez ou annulez vos modifications dans l'Aperçu. » Changer d'onglet ou fermer la fenêtre garde le brouillon.

#### B1 · Aperçu, lecture

Histoire (« Pas encore d'histoire. » si vide), trait d'origine, certifications avec ce qu'elles donnent à droite, armes en main (« Vide »).

#### B2 · Aperçu, modification

- Champs du `CharacterDraft` : nom, race, job, rang, réputation (−5 à +10), points du MJ (0 minimum, « N dépensés » à droite), histoire (4096 caractères).
- Barre « Modifications non enregistrées », « Annuler », « Enregistrer », visible seulement si le brouillon diffère. « Enregistrer » est désactivé si le nom est vide.
- « Enregistrer » applique **seulement les champs modifiés** à la copie, puis `UpdateCharacter` une seule fois : une synchronisation arrivée entre-temps n'est pas écrasée. Échec : le brouillon reste.
- Le rang ne modifie le moteur qu'après l'enregistrement, par le § 3.5.
- **Changement de job :** si des traits ou compétences équipés sont réservés à d'autres jobs, afficher sous le champ « {n} traits ou compétences sont réservés à un autre job. Ils restent équipés. » en attention.
- Portrait : « Changer… », « PNG, JPG ou WebP, 5 Mo au plus ». Garder `FileDialogManager`, les contrôles et les messages actuels.
- Sous la barre : « Certifications », « Accordées par un officier, enregistrées au clic », « Ajouter… » (C8), et « Retirer » par ligne.

#### B3 · Traits

- **Trait d'origine :** nom, « Certifié » s'il l'est, description, « Retirer ». Sans trait et en modification : liste déroulante des traits d'origine, certifiés d'abord.
- **Traits équipés :** « 3 sur 4 », en attention si le nombre dépasse les emplacements. Limite d'usage en étiquette.
- Un trait réservé à un autre job porte l'étiquette « Réservé à {jobs} » en attention, en lecture comme en modification.
- **Ajouter un trait :** recherche sur le nom et la description, et catégorie (Toutes, Connaissances, Rôle — DPS, Rôle — Soigneur, Rôle — Tank, Job). Les traits d'un autre job sont absents, comme aujourd'hui. « Équiper », ou bouton désactivé et raison du § 3.6 **à la place** de la description.
- Après chaque changement sur le personnage actif, les traits du moteur sont rafraîchis par le store ; ne plus appeler `RefreshEquippedTraits` depuis la vue.

#### B4 · Compétences

- « N points restants sur M ». Par compétence : nom, jauge, « N point(s) offert(s) » avec l'étoile, limite d'usage, étiquette d'autre job, description du niveau atteint. **En lecture**, afficher les descriptions de tous les niveaux acquis.
- En modification : « Niveau N » pour monter, désactivé avec la raison, et « Retirer ».
- **Apprendre :** recherche et catégorie (Toutes, Armes, les trois rôles, Job). « Coûte N point(s) » ou « Offert » : `max(0, StartLevel − points offerts)`. « Apprendre » vise `StartLevel`.

#### B5 · Inventaire

- Main principale et main secondaire : listes déroulantes des armes, avec « Vide ». Texte simple en lecture.
- Armes : « En main principale », « En main secondaire » (succès), « Non maîtrisée » (attention, via `IsWeaponUnmastered`), description. Puis les objets.
- « Supprimer » en erreur, avec confirmation : « Supprimer {objet} de l'inventaire ? »
- **Ajouter :** type, nom, compétence liée (armes ; « Aucune », puis « Maîtrisée » ou « Non maîtrisée »), description sur plusieurs lignes, « Ajouter ». Les champs ne se vident qu'après un succès.
- Si aucune arme en main n'est maîtrisée, le moteur passe le palier d'attaque à 8. L'afficher sous les mains : « Palier 8 sur les attaques : aucune arme maîtrisée en main. » Réutiliser la condition de `Plugin.EvaluateRequirements`, extraite dans une méthode partagée, sans la changer.

### C. Autres fenêtres

#### C1 · Raccourcis

- Mêmes actions que A1, avec passage à la ligne selon la largeur. Pied : « {Nom}, rerolls 3 sur 3 », dernier résultat ou « En attente… », « Reroll ». Icône `Cog` : ouvre C2.
- Lancer depuis cette barre **n'ouvre plus** la fenêtre principale. `/sts roll` l'ouvre toujours.
- Le mode édition actuel disparaît, remplacé par C2.

#### C2 · Mes actions (fenêtre)

- Cases à cocher de toutes les actions. Liste vide = toutes affichées (comportement actuel conservé). La **dernière case cochée est désactivée**, infobulle « Gardez au moins une action. » : sans cela, tout décocher réaffiche tout. Règles dans `QuickbarSelection`.
- Actions personnalisées : étiquette « personnalisée » et « Supprimer ».
- **Nouvelle action :** nom et « Compte pour », liste déroulante à cases à cocher des contextes connus (même source qu'aujourd'hui), qui reste ouverte entre deux clics. Afficher le nom de l'action qui porte le même identifiant, sinon l'identifiant avec des espaces à la place des `_`. « Les traits liés à ces jets s'appliquent. »
- Créer une action l'ajoute à la sélection si celle-ci n'est pas vide, **en un seul enregistrement**.

#### C3 et C7 · Réglages

`480 × 680`, redimensionnable.

- **Compte :** connecté : « Connecté : {nom} » et « Se déconnecter ». Sinon : nom, mot de passe, erreur, « Se connecter » (désactivé pendant l'appel). En « Ce PC seulement » : « Le compte ne sert qu'avec le site de la guilde. » Enregistrer les champs à la fin de la saisie, pas à chaque touche.
- **Lancer les dés avec :** « /random du jeu », « visible par tous » ; « Le plugin », « rapide, non vérifiable ».
- **Annoncer le résultat :** case, canal, aperçu du message. L'aperçu vient de `RollMessage`, qui sert aussi à l'envoi : dernier jet s'il existe, sinon exemple fixe. Texte envoyé **identique** à aujourd'hui, car SceneLog le reconnaît.
- **Source des fiches et des règles :** « Site de la guilde », « Ce PC seulement », adresse (site seulement), « Recharger les règles ».
- **Correction :** `MakeDataSource` ignore aujourd'hui `DataSourceMode` et interroge toujours le site. En « Ce PC seulement », utiliser `LocalJsonDataSource` seul. Changer de source recharge aussitôt les règles **et** les fiches : extraire dans une méthode le contenu du gestionnaire `OnAuthChanged` et l'appeler.
- **Correction :** une connexion ratée au démarrage fait basculer sur les fiches locales, n'y trouve pas le personnage actif et l'oublie **définitivement**. Ne pas effacer `ActiveCharacterId` après une connexion ratée : seulement si la liste demandée a été chargée et ne contient plus la fiche.
- **État des règles :** `CachedDataSource` retombe en silence sur le cache ou le fichier embarqué. Exposer l'origine (`Remote`, `DiskCache`, `Bundled`) et afficher « Règles du site », « Site injoignable : dernière copie » ou « Site injoignable : règles livrées avec le plugin ».

#### C4, C5, C8 · Popups modales

- **C4 :** « Supprimer la fiche de {nom} ? » ; connecté : « La fiche est aussi supprimée du site. C'est définitif. », en local : « C'est définitif. » Boutons « Annuler » et « Supprimer la fiche » (destructeur). Reste ouverte avec l'erreur en cas d'échec.
- **C5 :** « Commencer un nouvel event ? », « Vos rerolls repassent à {total} et le jet affiché s'efface. L'historique reste. », « Annuler », « Commencer ».
- **C8 :** nom, trait d'origine (« Aucun »), arme (« Aucune »), points offerts si une arme est choisie, « Annuler », « Ajouter ».

---

## 6. Lots

Chaque lot compile sans nouvel avertissement, avec tous les tests au vert, et le plugin reste utilisable.

**Rapport attendu à chaque fin de lot :** fichiers créés et modifiés, sortie de `dotnet build` et `dotnet test`, **liste des tests dans l'ordre d'écriture avec le message d'échec obtenu au rouge** (ou « comportement figé »), écarts par rapport au plan, doutes, points à tester en jeu.

### Lot 1 — Moteur

§ 3.1. Fichiers nommés : `STS.Domain/`, `STS.Domain.Tests/`.

Tests : total avec et sans trait permanent, trait contextuel ignoré ; `BasePalier` insensible au palier forcé ; `Mode` normal, choisi et imposé par un trait, en interne et en `/random` ; annulation d'un jet, d'un reroll (reroll rendu, palier forcé et résultat précédent conservés) et sans attente (sans effet). **Aucun test existant modifié.**

`feat(domain): expose reroll total, roll mode and pending roll cancellation`

### Lot 1 bis — `STS.Domain.Dice`

Sortir le moteur de dés de `STS.Domain`, puis le découper. **Aucune règle ne change.** Deux étapes, avec un arrêt et un rapport après chacune.

Fichiers nommés : `STS.Domain/`, `STS.Domain.Dice/`, `STS.Domain.Tests/`, `STSPlugin.sln`, `STSPlugin/`, `CLAUDE.md`.

#### Étape 1 — Déplacer

Créer `STS.Domain.Dice` (net10.0, mêmes réglages que `STS.Domain.csproj`, `RootNamespace` `Sts.Domain.Dice`) et l'ajouter à `STSPlugin.sln` avec les mêmes configurations que `STS.Domain`.

| Va dans `STS.Domain.Dice` | Reste dans `STS.Domain` |
|---|---|
| `StsEngine`, `RerollRules` | `Rank`, `RankKey` |
| `DiceSet`, `RollResult`, `RollEntry`, `RollSession`, `AppliedTraitEffects`, `EngineState` | `RollMode`, car `TraitEffect` s'en sert |
| les quatre use cases de dés : palier, résolution, choix du set, rerolls | `Trait`, `TraitEffect`, `RollAction`, `IStsLogger`, repositories, données |

- Dépendance : `STS.Domain.Dice` → `STS.Domain`, **jamais l'inverse**. Seuls `STSPlugin` et `STS.Domain.Tests` référencent le nouveau projet. Ni l'API, ni le site, ni l'admin, ni l'export, ni les Dockerfile ne changent.
- Namespace unique `Sts.Domain.Dice`, use cases compris. `Sts.Domain.UseCases` disparaît : retirer ses `using`, y compris celui de `Characterwindow.cs`.
- Déplacer le code tel quel : ni renommage, ni remaniement, ni correction.
- Dans les tests existants, **seules les lignes `using` peuvent changer**. Les tests restent dans `STS.Domain.Tests`.
- `CLAUDE.md` : structure de la solution, couches, dépendances et namespaces.

`refactor(domain): move dice engine to its own project`

#### Étape 2 — Découper `StsEngine`

| Classe | Seul rôle |
|---|---|
| `RerollRules` | total et restant. `RerollsLeft`, `Reroll` et `BeginReroll` l'utilisent tous les trois. `ICheckRerollUseCase` est conservé. |
| `TraitEffectResolver` | effets des traits sur un jet : bonus, malus, mode imposé, bonus sur 0, bonus sur reroll. Sans état : reçoit les traits, l'action et les dés, rend `AppliedTraitEffects`. |
| `IDiceRoller`, `RandomDiceRoller` | tirer un `DiceSet` |
| `StsEngine` | enchaîner les étapes, tenir la session, l'attente du `/random` et l'historique |

- API publique de `StsEngine` inchangée. `IDiceRoller` est un paramètre **facultatif en dernier** du constructeur et de `CreateDefault`, `RandomDiceRoller` par défaut.
- Conserver l'ordre des noms dans `BonusTraitNames` et `MalusTraitNames`, ainsi que les logs de diagnostic.
- `RollWithAction` et `ReceiveRandom` font chacun leur version du même enchaînement : le mettre en commun seulement si les tests figés restent verts sans modification.

**Avant de découper, figer le comportement actuel** avec un `FakeDiceRoller` à dés choisis. L'introduction de `IDiceRoller` est donc le premier pas, seul. Figer :

- jet normal, Avantage et Désavantage, égalité entre deux sets ;
- chaque type d'effet, avec et sans contexte, seul et cumulé ; malus qui ferait passer sous 0 ;
- reroll en interne et en `/random`, avec set écarté conservé ;
- palier forcé, historique limité à 8, `ResetEvent`, `ChangeRank`.

**Bugs de règles connus** (§ 1) : figés eux aussi, dans un fichier `KnownRuleIssuesTests.cs`, chaque test commençant par `BugConnu_` avec un commentaire qui dit ce qui serait attendu. Ne pas les corriger. Y mettre : reroll interne qui perd le palier 8, rerolls contextuels jamais accordés, second set tiré par le plugin en `/random`.

`refactor(domain): split dice engine responsibilities`

### Lot 2 — `/random`

§ 3.2, avec les fenêtres actuelles.

Pour tester le filtre sans Dalamud, extraire dans `Presentation/RandomRollReader.cs` une méthode pure `TryRead(bool isRandom, bool isLocalPlayer, string text, out int value)` ; `OnChatMessage` ne fait plus que l'appeler.

Tests : `RandomRollReader` : son propre `/random` accepté, celui d'un autre joueur refusé, autre type de message, texte sans nombre, 0, 999 et 1000 ; `RollTimeout` avant, à et après 5 s, arrêt et redémarrage ; reroll bloqué après un jet expiré, pas après un reroll expiré, débloqué par un résultat ou un nouvel event.
En jeu : un autre joueur lance `/random` pendant l'attente ; `/random` en groupe ; désactivation puis réactivation du plugin.

`fix(plugin): only accept own random and release pending rolls`

### Lot 3 — Enregistrements fiables

§ 3.3 à 3.6. Créer `CharacterEditor`, sans encore brancher les anciennes fenêtres.

Pour tester la remise à zéro sans Dalamud, extraire la décision du § 3.5 dans `Presentation/SessionResetGuard.cs` : `bool ShouldReset(Guid characterId, RankKey rank, Rank engineRank)`, qui retient le dernier personnage et le dernier rang.

Tests : `SessionResetGuard` : premier appel, même personnage et même rang, rang changé, autre personnage de même rang ; chaque statut et format d'erreur avec un faux `HttpMessageHandler` ; succès, refus, exception et appel concurrent de `CharacterEditor`, fiche d'origine intacte ; copie complète de tous les champs ; règles d'équipement, une par résultat.
En jeu : une synchronisation ne rend plus les rerolls ; changer de personnage les remet à zéro.

`fix(plugin): report failed saves and keep rerolls on sync`

### Lot 4 — Thème et composants

§ 4. Appliquer `StsWindow` aux fenêtres actuelles sans changer leur contenu.

En jeu : captures à l'échelle 100 % et 150 %.

`feat(plugin): add shared theme and widgets`

### Lot 5 — Dés et historique

A1 à A4, C5, C6.

Tests : `DiceCardModel` pour chaque état et chaque ligne du tableau, 0, 1 et plusieurs réussites, malus, set écarté, mode imposé ; mode changé après le jet sans effet sur le résultat affiché.

`feat(plugin): redesign dice tab and add history tab`

### Lot 6 — Personnages

A5, C4.

En jeu : création refusée par la limite, suppression de la fiche active, site coupé.

`feat(plugin): redesign characters tab`

### Lot 7 — Raccourcis et actions

C1, C2.

Tests : `QuickbarSelection` : liste vide, première case décochée, dernière protégée, tout recoché, identifiants inconnus ignorés, ajout et suppression d'une action personnalisée.

`feat(plugin): redesign quickbar and action picker`

### Lot 8 — Réglages

C3, C7. Fichier nommé : `STS.Domain/Data/Cache/CachedDataSource.cs`.

Tests : `RollMessage` comparé à des textes figés, pris sur le code actuel **avant** le déplacement ; origine des données dans les trois cas.
En jeu : passer d'une source à l'autre, connecté puis déconnecté.

`feat(plugin): redesign settings and honor local mode`

### Lot 9 — Fiche : en-tête et Aperçu

B1, B2, C8. Créer `SheetWindow` **à côté** de `CharacterWindow`, ouverte par la commande temporaire `/sts sheet` pour le personnage actif.

Tests : `CharacterDraft` : modifié ou non, seuls les champs changés sont appliqués, annulation ; `JobCompatibility` ; `DiscordSheetFormatter` comparé à un texte figé pris sur le code actuel avant le déplacement.
En jeu : modifier puis synchroniser, échec d'enregistrement, changement de job.

`feat(plugin): add new character sheet overview`

### Lot 10 — Fiche : traits et compétences

B3, B4.

Tests : `TextSearch` (casse, accents, vide) ; coût d'apprentissage avec et sans points offerts.

`feat(plugin): add traits and abilities tabs`

### Lot 11 — Fiche : inventaire et bascule

B5. « Ouvrir la fiche » ouvre `SheetWindow`. Supprimer `CharacterWindow`, `/sts sheet`, `UpdateCharacter`, `RefreshCharacterWindows` et le code mort. Fichiers nommés : `CLAUDE.md` (décrire `StsWindow`, `CharacterEditor`, `SheetWindow` ; retirer ce qui n'est plus vrai sur `_character` et `UpdateCharacter`) et `STS_ROADMAP.md` (cocher ce qui est corrigé, ajouter les bugs de règles du § 1).

`feat(plugin): switch to new character sheet`

---

## 7. Recette finale, en jeu

- [ ] Jet libre et action, en `/random` et en interne ; reroll jusqu'à épuisement ; nouvel event.
- [ ] `/random` d'un autre joueur pendant l'attente : ignoré.
- [ ] Aucune réponse au `/random` : boutons rendus après 5 s, reroll non perdu.
- [ ] Synchroniser et équiper un objet pendant un event : rerolls et résultat conservés.
- [ ] Site coupé : chaque modification refusée affiche une erreur, et la fiche affichée ne change pas.
- [ ] Changement de job : avertissement, rien n'est retiré.
- [ ] Fiche ouverte, modifiée sur le site, puis synchronisée : à jour.
- [ ] Mode « Ce PC seulement » : aucun appel au site.
- [ ] Échelle Dalamud à 100 % et 150 % : rien de coupé.
- [ ] Message de chat inchangé, et reconnu par SceneLog.
