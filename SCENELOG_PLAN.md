# SceneLog — Plan d'implémentation V1

Plugin Dalamud qui enregistre des scènes RP, les nettoie, les range et les exporte.
Plugin indépendant de STSPlugin, hébergé dans la même solution.

- **Décide :** Vivien. **Code :** Mistral. **Relit :** Claude, après chaque lot.
- **Base vérifiée :** `master` au commit `d4d1b75` (21/12/2026), Dalamud API 15 (`15.0.4.3`), `Dalamud.NET.Sdk/15.0.0`, .NET 10.

---

## 0. Consignes pour Mistral

1. Lire `CLAUDE.md` avant de commencer, surtout « Pièges connus ».
2. Faire **un seul lot à la fois**, dans l'ordre, puis s'arrêter et rendre le rapport (§ 7).
3. Ne pas lancer git. Vivien gère branches, commits et push.
4. Ne modifier aucun fichier hors de `SceneLog*/`, sauf ceux que le lot nomme.
5. Ne pas inventer d'API Dalamud. Si un membre n'est ni dans ce plan ni dans STSPlugin, vérifier dans les sources de Dalamud ; sinon, le signaler dans le rapport.
6. Ne pas copier de code d'autres plugins de log.
7. Si une règle de ce plan semble fausse ou impossible, **s'arrêter et le dire** plutôt que de la contourner.
8. xmldoc en français sur tous les membres publics. xUnit + FluentAssertions, fakes écrits à la main.
9. **Ne jamais lire, écrire ni exécuter quoi que ce soit hors du dépôt sans demander à Vivien au préalable.**

---

## 1. Périmètre

### Dans la V1

| Volet | Contenu |
|---|---|
| **Capturer** | Démarrer, mettre en pause, reprendre, arrêter. Titre et lieu. Récupération des dernières minutes. Reprise après un crash. **Choix des participants** (tout le monde ou sélection, lot 5.3). |
| **Nettoyer** | Retrait du HRP, recollage des messages coupés, exclusion de participants, masquage et restauration ligne par ligne. |
| **Relire** | Bibliothèque de scènes, recherche par titre, lieu, participant et date. |
| **Exporter** | Markdown, HTML, Discord (blocs à copier). Styles « Récit » et « Journal ». Alias de personnages. |

### Hors V1

Envoi réseau (webhook, API STS), lien avec les fiches, réécriture par IA, interface en anglais, réorganisation manuelle des lignes, dépôt officiel Dalamud.

### Principes à ne jamais casser

1. **100 % local.** Aucun `HttpClient`, aucun appel réseau.
2. **Le brut est immuable.** Une ligne enregistrée n'est jamais modifiée. Le nettoyage est une *vue calculée*, toujours réversible.
3. **Rien sur disque sans action du joueur.** La mémoire tampon reste en RAM.
4. **L'enregistrement est toujours visible** à l'écran.
5. **Aucun message envoyé dans le chat du jeu** par le plugin.

---

## 2. Architecture

```
SceneLog.Domain/     net10.0, aucune dépendance (ni Dalamud, ni STS.*)
├── Models/          Scene, SceneEntry, Speaker, options
├── Capture/         SceneRecorder, tampon, TextSanitizer
├── Cleaning/        SceneCleaner et ses étapes
├── Export/          ISceneExporter + 3 implémentations
├── Library/         SceneLibraryFilter (recherche, dates, tri — lot 5.1)
├── Repositories/    ISceneRepository (interface seule)
└── UseCases/

SceneLog/            Plugin Dalamud
├── Plugin.cs, Configuration.cs, SceneLog.json
├── Chat/            ChatCaptureService, ChatMessageMapper
├── Players/         PlayerCandidate, PlayerCatalog (pur), GamePlayerReader (lot 5.3)
├── Repository/      FileSceneRepository, AtomicFile
├── Services/        SceneWriter (écriture en arrière-plan)
├── Windows/         MainWindow, SceneWindow, ExportWindow
└── Resources/       Strings.cs (tous les libellés)

SceneLog.Tests/      net10.0-windows7.0, référence les deux projets
```

- Namespaces : `SceneLog.Domain.*` et `SceneLog.*`.
- **Aucune référence vers `STS.*`**, dans aucun sens : le plugin doit servir hors de la guilde.
- `FileSceneRepository` et `SceneWriter` n'utilisent aucun type Dalamud, pour être testables. Le dossier racine leur est passé en `string`.
- Tous les libellés passent par `Strings.cs`, pour pouvoir traduire plus tard.

### Modèles

```csharp
public enum SceneChannel
{
    Say, Emote, StandardEmote, Yell, Shout, Party, Alliance,
    FreeCompany, Linkshell, CrossLinkshell, TellIncoming, TellOutgoing, Random,
    PlaceChange   // lot 5.4, ajouté en dernier : séparateur de lieu, jamais un message
}

/// Key = "Nom@Monde", ou "Nom" si le monde est inconnu.
public sealed record Speaker(string Name, string? World);

/// Immuable. Id croissant, unique dans la scène.
public sealed record SceneEntry(
    int Id, DateTimeOffset At, SceneChannel Channel, int? ChannelIndex,
    Speaker? Speaker, string Text);

public enum SceneStatus { Recording, Paused, Finished }
public enum EntryOverride { Hide, Show }
public enum ParticipantMode { Everyone, Selected }   // lot 5.3

public sealed class Scene   // métadonnées et réglages, SANS les entrées
{
    public int SchemaVersion { get; set; } = 1;
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Place { get; set; } = "";
    public string? StartGamePlace { get; set; }   // lieu du JEU au démarrage (lot 5.4), null dans les anciens fichiers
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public SceneStatus Status { get; set; }
    public int EntryCount { get; set; }
    public List<Speaker> Speakers { get; set; } = [];
    public HashSet<string> ExcludedSpeakers { get; set; } = [];        // Speaker.Key
    public HashSet<SceneChannel> ExcludedChannels { get; set; } = [];   // canaux masqués dans la vue nettoyée
    public ParticipantMode ParticipantMode { get; set; } = ParticipantMode.Everyone;   // lot 5.3
    public List<Speaker> SelectedParticipants { get; set; } = [];                     // lot 5.3
    public Dictionary<string, string> Aliases { get; set; } = [];      // Key → nom affiché
    public Dictionary<int, EntryOverride> Overrides { get; set; } = [];
    public CleaningOptions Cleaning { get; set; } = new();
}

public sealed class CleaningOptions
{
    public bool KeepRolls { get; set; } = true;
    public bool CleanSimpleParentheses { get; set; } = true;   // activé par défaut
}
```

### Stockage

```
{ConfigDirectory}/scenes/{id}/scene.json       métadonnées, écriture atomique
{ConfigDirectory}/scenes/{id}/entries.jsonl    une SceneEntry par ligne, ajout seul
```

- UTF-8 sans BOM, énumérations en texte, `\n` en fin de ligne.
- La bibliothèque ne lit que les `scene.json`.
- Un `scene.json` illisible n'empêche pas de lister les autres. Il est signalé dans la fenêtre et **jamais écrasé ni supprimé**.
- `entries.jsonl` : une **dernière** ligne tronquée est ignorée (crash). Une ligne invalide ailleurs est sautée et comptée ; le nombre est affiché.
- Avant d'ajouter à un fichier dont la dernière ligne est tronquée (reprise), la retirer.
- `AtomicFile` : reprendre le comportement de `STS.Api/Utils/AtomicFile.cs`, sans référencer le projet.

---

## 3. Capture : faits vérifiés sur l'API 15

- S'abonner à `IChatGui.ChatMessageUnhandled` (`void Handler(IChatMessage message)`) : on ignore ainsi ce qu'un autre plugin a masqué. **Se désabonner au `Dispose`.**
- L'objet `IChatMessage` est **réutilisé** par Dalamud. Extraire tout le texte de façon synchrone dans le handler ; ne jamais le garder ni le passer à une `Task`.
- Une exception du handler ne doit jamais remonter : `try/catch` + log **sans le texte du message**.
- `Timestamp` est un `int` (secondes Unix). **Relevés solo (22/12/2026) : il vaut 0 dans tous les cas** → prendre l'heure de réception.

### Canaux

| `XivChatType` | `SceneChannel` | Par défaut |
|---|---|---|
| `Say` | Say | oui |
| `CustomEmote` | Emote | oui |
| `StandardEmote` | StandardEmote | oui |
| `Yell`, `Shout` | Yell, Shout | oui, non |
| `Party`, `CrossParty` | Party | oui |
| `RandomNumber` | Random | oui |
| `Alliance`, `FreeCompany` | idem | non |
| `Ls1`–`Ls8`, `CrossLinkShell1`–`8` | Linkshell, CrossLinkshell + index | non |
| `TellIncoming`, `TellOutgoing` | idem | non, avec avertissement |

Tout autre type est ignoré. Attention : `CrossLinkShell1` vaut 37, mais `2` à `8` valent 101 à 107. Utiliser les noms, pas un calcul.

### Interlocuteur

`SourceKind`/`TargetKind` sont des `XivChatRelationKind` (`Dalamud.Game.Text`, clone de build de `EntityRelationKind` de FFXIVClientStructs) : `None`, `LocalPlayer`, `PartyMember`, `AllianceMember`, `OtherPlayer`…

Dans l'ordre (relevés solo **et** à plusieurs) :

1. `TellOutgoing` : le `Sender` affiché est le **destinataire** → `Speaker = joueur local` (`CharacterName` + `HomeWorld`).
2. `Random` : `Sender` vide. Si `SourceKind == LocalPlayer` → joueur local ; sinon **premier `PlayerPayload` de `Message`**, `null` s'il n'y en a pas.
3. `PlayerPayload` présent dans `Sender` (**confirmé** pour Say, CustomEmote, Party, TellIncoming) : `PlayerName` + `World.ValueNullable?.Name.ExtractText()`.
4. Sinon, nom du `Sender` = textes **avant** l'icône CrossWorld éventuelle, monde = textes **après** (nettoyés). `StandardEmote` d'un autre joueur : si le Sender porte l'icône CrossWorld, ce monde **fait foi** (même si `Message` contient un `PlayerPayload`) ; sinon prendre dans `Message` le `PlayerPayload` dont le nom est celui du `Sender`.
5. Joueur local : nom en `TextPayload` dans `Sender` (avant l'icône CrossWorld éventuelle), **précédé en équipe d'un symbole** (`\uE0E1`, `\uE091`…) → comparer **après nettoyage** ; `Speaker = CharacterName + HomeWorld`.
6. Sinon : nom nettoyé + monde du Sender s'il est connu (icône CrossWorld), sinon `CurrentWorld` en dernier recours.

### Texte

Le texte est construit **payload par payload** depuis `Message` (pas `TextValue`) : tout payload portant du texte lisible (`ITextProvider` : `TextPayload`, `AutoTranslatePayload`, `NewLinePayload`, `SeHyphenPayload`…) → son texte ; `IconPayload` **CrossWorld** (`BitmapFontIcon.CrossWorld`) → « `@` » à sa place, sinon nom et monde seraient collés — **non observé en jeu, à tester** ; autres icônes (dé…) et `PlayerPayload` → rien (le nom est porté par le payload texte voisin).

Puis `TextSanitizer` retire les caractères privés du jeu (`U+E000`–`U+F8FF` : marqueurs d'auto-traduction `\uE040`/`\uE041`, symboles d'équipe) et les caractères de contrôle (`\r` `\n` `\t` → espace), puis réduit les espaces multiples. Il conserve accents, guillemets, tirets et apostrophes **tels quels**. Un texte vide après nettoyage n'est pas enregistré.

### Jets STS

STSPlugin poste déjà ses jets dans le chat sous la forme `[STS] …`. Ils sont donc captés chez **tous** les participants, **sans IPC**. Est un jet : une entrée `Random`, ou un texte qui commence par `[STS] `.

---

## 4. Enregistrement

### `SceneRecorder` (domain, sans I/O)

- États : `Idle`, `Recording`, `Paused`.
- `Idle` : les messages vont dans le tampon, si l'option est active.
- `Recording` : les messages reçoivent un `Id` et rejoignent la file d'écriture.
- `Paused` : les messages sont ignorés, y compris par le tampon.
- **Mode `Selected` (lot 5.3)** : un message hors sélection n'est **jamais enregistré** — ni Id, ni file, ni disque (`Speaker` null = hors sélection ; le joueur local est toujours enregistré). Le tampon est **filtré à la promotion**, au démarrage (voir lot 5.3).
- Tampon : 10 minutes par défaut (réglable de 0 à 60 ; 0 = désactivé), 2 000 entrées maximum.
- Au démarrage avec « inclure les dernières minutes », le tampon devient le début de la scène et `StartedAt` prend l'heure de la première entrée — en mode Selected, la première entrée **retenue** ; s'il n'y en a aucune, l'heure du démarrage (lot 5.3). Le tampon est vidé **dans tous les cas**.
- L'heure vient d'un `TimeProvider` injecté, pour les tests.
- Accès protégés par un seul `lock`, sans I/O à l'intérieur.

### `SceneWriter` (plugin)

- Écrit la file toutes les 2 secondes, et immédiatement à la pause et à l'arrêt.
- Une seule écriture à la fois (`SemaphoreSlim`).
- En cas d'échec : **les entrées restent en file**, l'erreur est affichée, nouvel essai au cycle suivant. Aucun doublon après un nouvel essai.
- Au `Dispose` : arrêt de la boucle, dernière écriture, attente de 3 secondes maximum.

### Crash, déconnexion

- Une déconnexion du jeu ne termine pas la scène.
- Au chargement, une scène `Recording` ou `Paused` sur disque est **interrompue** : proposer « Reprendre » ou « Terminer ». Ne jamais reprendre tout seul.
- À la reprise, relire `entries.jsonl` : le prochain `Id` est max + 1 ; recalculer `EntryCount` et `Speakers`.
- « Terminer » met `EndedAt` à l'heure de la dernière entrée.

---

## 5. Nettoyage

`SceneCleaner.Clean(Scene, IReadOnlyList<SceneEntry>)` est une fonction pure qui rend :

```csharp
public sealed record SceneLine(
    IReadOnlyList<int> SourceIds, DateTimeOffset At, SceneChannel Channel,
    Speaker? Speaker, string DisplayName, string Text, bool IsRoll);

public enum HiddenReason { Manual, ExcludedSpeaker, ExcludedChannel, OutOfCharacter, RollsDisabled }
public sealed record HiddenEntry(int Id, HiddenReason Reason);
public sealed record CleanedScene(
    IReadOnlyList<SceneLine> Lines, IReadOnlyList<HiddenEntry> Hidden);
```

Ordre des étapes :

1. **Choix manuel.** `Hide` masque. `Show` garde le texte brut et saute les étapes 2 à 5, mais la ligne peut être recollée.
2. **Participants exclus.**
3. **Canaux exclus.** `Scene.ExcludedChannels` masque tout le canal (raison `ExcludedChannel`). Vide par défaut ; un ancien `scene.json` sans ce champ se lit avec une liste vide (SchemaVersion reste à 1).
4. **Jets**, si l'option « garder les jets » est désactivée.
5. **HRP.**
6. **Recollage.**

### HRP

| Cas | Résultat |
|---|---|
| `((je reviens))` | masqué |
| `Elle sourit. ((brb))` | `Elle sourit.` |
| `((message long` puis, même personne et même canal, `la suite))` en 60 s ou moins | les deux masqués **ainsi que les messages intermédiaires de la même personne, du même canal et du même index** |
| `((je reviens` puis `désolé ^^))` | comportement multi-messages inchangé : le premier est masqué, le second reste `désolé ^^))` ; un smiley ne ferme pas une ouverture d'un autre message |
| `((jamais refermé` | texte retiré à partir de `((` ; les messages suivants sont intacts |
| `je reviens ))` sans ouverture | masqué — **sauf** si des « ( » simples sont encore ouverts dans le même message |
| `((Merci ^^)) HELP` | `HELP` : si un `((` est encore ouvert dans le même message et qu'aucun `))` normal ne le ferme plus loin, le `))` après `:` `;` `=` `^` le ferme |
| `Elle rit. ((désolée :)))` | `Elle rit.` ; avec trois `)` après le smiley, le premier appartient au smiley et les deux suivants ferment |
| `((haha :))) HELP` | `HELP` (même règle des trois `)`) |
| `((merci :)) et bisous)) ok` | `ok` : la fermeture normale plus loin est conservée |
| `((Merci ^^))` | masqué |
| `haha :))`, `haha :)))`, `:((` | **intacts** : aucun `((` ouvert dans le message |

Une fermeture double reconnue après un smiley ne laisse aucune ouverture en attente pour les messages suivants.

Après un retrait « ( ) » ou « (( )) », une entrée sans lettre ni chiffre est masquée avec `OutOfCharacter`, sauf si le texte restant est exactement `…` ou `...`. Sans retrait, le texte n'est jamais modifié : `!` seul reste visible.

#### Parenthèses simples

L'option `CleanSimpleParentheses`, activée par défaut, porte le libellé « Retirer le texte entre parenthèses ». Son nom de propriété est conservé pour lire les scènes déjà enregistrées.

- **Retrait.** Tout groupe « ( … ) » fermé est retiré via `Removals`, où qu'il soit ; un groupe et ses imbriqués ne comptent que pour un retrait. Exemples : `(BONJOUR) HELP` → `HELP` ; `Il sourit (brb) et s'assoit.` → `Il sourit et s'assoit.` ; `(a) texte (b)` → `texte` ; `(a) texte :)` → `texte :)` ; `Elle sourit (un peu).` → `Elle sourit.` ; `Elle sourit (un peu (beaucoup))` → `Elle sourit`. `(BONJOUR)` seul est masqué avec `OutOfCharacter`.
- **Intacts.** Les marqueurs `(n/total)` et `(suite)` sont préservés partout selon `IsRejoinMarker`. Une parenthèse jamais refermée reste, mais un groupe fermé plus loin est retiré : `Elle (hésite (brb) encore` → `Elle (hésite encore`. `a)` sans ouverture et les smileys `:)`,`;)`,`:(` restent intacts. Les choix manuels `Show` et les changements de lieu sont ignorés. Pour les jets (`IsRoll`), aucune parenthèse simple n'est retirée ; le traitement actuel de « (( )) » est conservé.
- **Smiley fermant.** Un `)` précédé de `:` `;` `=` `^` ne ferme rien, sauf à la profondeur 1 si aucune `)` normale ne ferme ce groupe plus loin ; le premier smiley ferme alors. `(Merci ^^) HELP` → `HELP` ; `(a ^^) texte (b)` → `texte` ; `(merci :) et bisous) ok` → `ok`.
- **Espaces.** Les espaces doubles sont réduits et le texte est rogné, sans jamais ajouter d'espace : `prêt(e)s` → `prêts`. Seulement à l'endroit d'un retrait, il n'y a pas d'espace avant `.` `,` `…` ; l'espace avant `!` `?` `;` `:` est conservé. Les autres espacements ne sont pas corrigés.

`SceneLine.IsShortened` et `SceneDisplayRow.IsShortened` indiquent qu'au moins un message de la ligne a été raccourci par « ( ) » ou « (( )) », y compris dans un recollage. `Show` restaure le texte brut et met ce drapeau à faux ; le retour au choix automatique le rétablit si le nettoyage raccourcit encore la ligne.

### Recollage

Deux messages se recollent s'ils ont la **même personne**, le **même canal**, **120 secondes d'écart au plus**, et l'un de ces indices :

1. Numérotation qui se suit : `(1/3)` puis `(2/3)`, ou `1/3` puis `2/3`, en début ou en fin de texte, même total. **Valide seulement si 1 ≤ n ≤ total** (« 24/12 », une date, n'en est pas une).
2. Le premier finit par `>`, `>>`, `→`, `+`, `[…]`, `[...]` ou `(suite)`.
3. Le second commence par `>`, `→`, `[…]`, `[...]` ou `(suite)`.
4. Le premier fait au moins 400 octets UTF-8 et ne finit ni par `.` `!` `?` `…`, ni par un guillemet fermant.

- Des messages d'autres personnes peuvent s'intercaler. Le résultat prend la place et l'heure du **premier** morceau.
- Les marqueurs sont retirés **seulement** des messages recollés. La numérotation n'est retirée que des morceaux recollés **grâce à elle** (un long message recollé par sa longueur garde son « 3/4 »). Jointure par une espace.
- `HrpStep` passe avant le recollage, qui travaille sur le texte déjà nettoyé : `(1/2) début` puis `(2/2) (brb) fin` donne `début fin` ; `(1/2) début` puis `(2/2) (brb)` donne `début`.
- `…` ou `...` seuls ne sont pas des marqueurs.
- Jamais de recollage pour les jets, `StandardEmote` et `Random`.
- Une chaîne peut compter plus de deux messages ; l'écart se mesure entre morceaux voisins.

---

## 6. Export

```csharp
public enum ExportStyle { Narrative, Journal }
public sealed record ExportOptions(ExportStyle Style, bool IncludeHeader, bool IncludeWorld);

public interface ISceneExporter
{
    string FileExtension { get; }
    string Export(Scene scene, CleanedScene cleaned, ExportOptions options);
}
```

`DisplayName` est l'alias s'il existe, sinon le nom. Le monde n'apparaît que si l'option est cochée, jamais pour un alias. L'alias remplace aussi le nom complet du personnage **dans le texte** des lignes, sinon les emotes standards et les `/random` le révéleraient.

| Ligne | Récit (Markdown) |
|---|---|
| Say, Party, etc. | `**Eleanor** : Bonsoir.` |
| Emote | `**Eleanor** pose son arme.` |
| StandardEmote | `_Eleanor salue Adrila._` |
| Jet STS | `> **Eleanor** — [STS] …` |
| Random | `> texte du jeu` |

Pour `StandardEmote` et `Random`, si le texte ne contient pas le nom du `Speaker` (ex. « Vous affichez… », « Vous jetez les dés… »), **préfixer par « `DisplayName` — »**. Ne pas réécrire la phrase. Rien à préfixer si `Speaker` est null.

Le style **Journal** ajoute `[21:43]` en tête et le canal s'il n'est ni Say ni Emote. Heures en fuseau local, `TimeZoneInfo` injecté pour les tests.

- **Markdown** : échapper `\` `` ` `` `_` `<` `>` `[` `]`. Garder les `*` s'ils sont en nombre pair, sinon les échapper. Une ligne vide entre deux lignes.
- **HTML** : fichier autonome, CSS intégré, clair et sombre, lisible à l'impression. Aucun script, aucune ressource externe. **Tout** texte passe par `WebUtility.HtmlEncode`. Couleur des noms selon l'ordre d'apparition, jamais selon `GetHashCode()` (aléatoire à chaque lancement).
- **Discord** : comme Markdown, sans échapper `[` et `]`. Insérer `U+200B` après chaque `@`. Méthode `Split` : blocs de 1 900 caractères maximum, coupés entre deux lignes ; une ligne trop longue est coupée à une espace.
- **Nom de fichier** : `2026-12-21 - Titre.md`. Retirer les caractères interdits par Windows, les points et espaces finaux ; gérer les noms réservés (`CON`, `NUL`…) et le titre vide ; 80 caractères maximum pour le titre.

---

## 7. Lots

Chaque lot compile sans nouvel avertissement, avec tous les tests au vert.

**Rapport attendu à chaque fin de lot :** fichiers créés et modifiés, sortie de `dotnet build` et `dotnet test`, écarts par rapport au plan, doutes, points à tester en jeu.

### Lot 0 — Squelette et sonde

- Créer les trois projets et les ajouter à `STSPlugin.sln`. Pour `SceneLog`, les lignes `Debug|x64` et `Release|x64` pointent vers `x64`, comme pour STSPlugin ; les deux autres projets restent en `Any CPU`.
- `SceneLog.csproj` : `Dalamud.NET.Sdk/15.0.0`. Redéfinir **`Version` et `AssemblyVersion`** à `1.0.0.0` : `Directory.Build.props` impose sinon la version de STSPlugin aux deux.
- **Ne pas recopier** la cible `UpdateRepoJson` de STSPlugin.
- `SceneLog.json` (manifeste), fenêtre vide, commande `/scenelog`.
- Commande temporaire `/scenelog probe` : active ou coupe l'écriture dans le log, pour les canaux du § 3, du type, du `Timestamp`, de `SourceKind`, de la liste des payloads de `Sender` (type + texte) et de `Message.TextValue`.

**Test en jeu, par Vivien, avant le lot 3 :** un exemple de chaque cas — soi-même en `/say`, `/em` et équipe ; un joueur du même monde ; un joueur d'un autre monde ; une emote standard ; un `/random` ; un texte d'auto-traduction ; un jet STS. Remplacer les noms des autres joueurs avant de partager le résultat. Ces relevés deviennent les données de test du lot 3. **S'ils contredisent le § 3, corriger le plan d'abord.**

`feat(scenelog): add plugin skeleton and chat probe`

### Lot 1 — Domaine : modèles et enregistreur

Modèles, `TextSanitizer`, `SceneRecorder`, `ISceneRepository`.

Tests : chaque transition d'état ; tampon limité en durée et en nombre ; tampon vidé au démarrage avec et sans inclusion ; rien d'enregistré en pause ; `Id` continus après une reprise ; accents et apostrophes intacts.

`feat(scenelog): add scene model and recorder`

### Lot 2 — Stockage

`AtomicFile`, `FileSceneRepository`, `SceneWriter`. Tests sur un dossier temporaire réel.

Tests : aller-retour complet ; dernière ligne tronquée, puis reprise ; ligne invalide au milieu ; `scene.json` corrompu parmi des valides ; échec d'écriture puis nouvel essai sans perte ni doublon ; suppression limitée au dossier de la scène.

`feat(scenelog): add local scene storage`

### Lot 3 — Capture en jeu

`ChatMessageMapper`, `ChatCaptureService`, `Configuration`. Commandes `/scenelog start [titre]`, `pause`, `resume`, `stop`. Lieu prérempli depuis le territoire courant (`IClientState.TerritoryType` et `IDataManager`), modifiable. Indicateur `IDtrBar` : `REC 00:42` ou `PAUSE`, masqué à l'arrêt, clic = ouvrir la fenêtre, retiré au `Dispose`. Retirer la sonde.

Isoler les règles d'identité dans une fonction sans type Dalamud (nom et monde du payload, texte brut, joueur local, monde courant), testée avec les relevés du lot 0.

`feat(scenelog): capture roleplay scenes from chat`

### Lot 4 — Nettoyage

`SceneCleaner` et ses étapes. Un test par ligne du tableau HRP et par indice de recollage, plus : messages intercalés, chaîne de quatre morceaux, écart de 121 secondes, `1/2 pomme` isolé, `Show` sur une ligne HRP, scène vide.

`feat(scenelog): add scene cleaning pipeline`

### Lot 5.1 — Bibliothèque

`MainWindow` (sections simples, **pas de BeginTabBar**) : commandes d'enregistrement (`start [titre]`, `pause`, `resume`, `stop`) et case « inclure les N dernières minutes » (N = tampon configuré) **affichant le nombre de messages disponibles**. Section scènes interrompues : Reprendre / Terminer — **Reprendre désactivé si une scène est déjà active**.

Liste triée de la plus récente à la plus ancienne, **chargée en arrière-plan, jamais dans `Draw()`** : numéro de version, un résultat périmé est jeté ; une erreur s'affiche **sans nouvel essai à chaque image**. Recherche (titre, lieu, participant — noms **et alias** — sans tenir compte des accents ni de la casse). Filtre par dates à **presets** (Tout / 7 / 30 derniers jours) : **jours calendaires en heure locale, aujourd'hui inclus**, `TimeZoneInfo` et `TimeProvider` injectés.

**Renommage (titre ET lieu)** : flush puis lecture ; **refusé sur la scène active** (sa copie en mémoire écraserait la modification) et sur une scène avec des entrées en attente — **bouton désactivé** dans ces cas. **Suppression avec confirmation** : « active » et « entrées en attente » vérifiés **dans le sémaphore du writer**, pas seulement avant ; passe par `SceneWriter` (`DeleteSceneAsync` sur `ISceneWriteQueue`), qui retire les métadonnées en attente. **Dossiers illisibles signalés, sans bouton de suppression.** **Boutons désactivés pendant une opération.**

Domain pur : filtre/tri/recherche et use cases renommage/suppression, tests d'abord.

`feat(scenelog): add scene library window`

### Lot 5.2 — Réglages et rappel

Réglages dans `MainWindow`, dans un **onglet géré à la main** (`_activeTab`, pas de BeginTabBar) : un toggle par `SceneChannel` (Linkshell et CrossLinkshell = un toggle chacun, les 8 index couverts), durée du tampon (via `SetBufferMinutes`, appliquée au `IsItemDeactivatedAfterEdit` — pas à chaque valeur intermédiaire ; réduire efface des messages), options de nettoyage par défaut (**nouvelles scènes seulement**). **`EnabledChannels` vaut null au départ : la liste est créée à partir des défauts à la première modification, via `WithChannel` qui retourne une NOUVELLE liste (jamais de modification en place — la capture lit `GetEnabledChannels()` à chaque message).** **Avertissement à l'activation des tells.** **Sauvegarde au changement, pas à chaque image.**

Au premier enregistrement, un **rappel unique** (flag `ReminderSeen` dans `Configuration`) : prévenir les autres joueurs, avec un bouton **copier** (presse-papiers, rien n'est envoyé). **Noté comme vu quand le joueur le ferme, pas quand il s'affiche. Ne bloque pas le démarrage. Même rappel après `/scenelog start`.** Phrase : « (Je garde une trace écrite de la scène. Dites-moi si vous préférez ne pas y figurer.) »

`feat(scenelog): add settings and recording reminder`

### Lot 5.3 — Choix des participants

Séquencement : **après validation de 5.2**. Tests d'abord.

**Domain**

- `Scene.ParticipantMode` : `Everyone` (défaut) ou `Selected`. `Scene.SelectedParticipants` : `List<Speaker>`. Copiés dans `CopyScene`, sauvegardés (la reprise après un crash garde le choix). Une ancienne `scene.json` se lit en `Everyone`. SchemaVersion reste à 1.
- Filtre dans `SceneRecorder`, **sous le verrou** : en mode `Selected`, un message hors sélection n'est **pas enregistré** — ni Id, ni file, ni disque. `Speaker` null = hors sélection.
- Comparaison : **une seule fonction du Domain** (`Speaker.Matches(other)`), testée — par nom + monde, par nom seul si l'un des mondes est inconnu. Ne modifie **ni `Key` ni l'égalité du record**.
- Le joueur local est **toujours** enregistré, sans pouvoir être retiré.
- Tampon : à l'arrêt, aucune scène n'existe donc aucune sélection — le tampon garde tout, **en mémoire seulement**. **Filtre à la promotion, au démarrage** : en Selected, les messages hors sélection sont jetés avec le reste du tampon, jamais écrits. `StartedAt` = première entrée **retenue** ; s'il n'y en a aucune, l'heure du démarrage.
- Modifiable en cours de scène, effet immédiat : ajouter quelqu'un ne récupère pas le passé ; retirer quelqu'un garde ses lignes déjà écrites.
- Personnes ayant parlé hors sélection : liste de noms **en mémoire seulement**, sans texte, vidée à l'arrêt.

**Plugin**

- Libellés : « **Participants enregistrés** » (capture) ; le lot 6 utilise « **Masqués à la lecture** » pour `ExcludedSpeakers`. Au démarrage et pendant la scène : « Tout le monde » ou « Participants choisis ».
- **Démarrage en Selected : depuis la fenêtre uniquement** — le mode et la liste se règlent avant de cliquer sur Démarrer et passent par `StartScene`. `/scenelog start` reste en « Tout le monde ». **Chaque nouvelle scène repart sur « Tout le monde ».** Démarrer en Selected avec une liste **vide** est permis : seul le joueur local est enregistré, et la fenêtre le signale.
- Ajout depuis : équipe, personnages autour, personnes ayant déjà parlé. Personnages autour : lecture **sur le fil du jeu, au clic seulement** (ouverture de la liste, bouton Actualiser), pas à chaque image. Nom + monde d'origine, triés par distance, avec recherche. **Copier noms, mondes et distances — ne garder aucune référence aux objets du jeu.** Rien n'est sauvegardé tant que la personne n'est pas choisie.
- Section « Ont parlé hors sélection » avec un bouton Ajouter, et la mention que leurs messages précédents ne sont pas récupérables.
- API Dalamud (`IObjectTable`, `IPartyList`) : **vérifier les membres dans les sources, ne rien inventer**.

**Tests** : hors sélection jamais dans la file ni sur disque ; Id continus ; joueur local toujours présent ; ajout et retrait en cours de scène ; tampon filtré ; reprise après crash ; ancien fichier.

**Précisions validées (relecture)** :

1. **Joueur local** : l'enregistreur ne connaît pas le personnage. Le mapper indique `IsLocal` (il le sait déjà), transmis à `Capture` et conservé dans le tampon. Pas de comparaison de noms dans l'enregistreur. `IsLocal` n'est jamais écrit sur disque.
2. **« Ont parlé hors sélection »** : une personne une seule fois, 50 au maximum, de la plus récente à la plus ancienne. Vidée à l'arrêt et au démarrage. Ajouter quelqu'un à la sélection le retire de cette liste.
3. **Modifier la sélection pendant une scène** : `UpdateCurrentScene` puis `EnqueueScene` (use case dédié), pour que le choix survive à un crash.
4. **Personnages autour** : joueurs uniquement (`IPlayerCharacter`, sans PNJ), sans mon personnage, sans doublon avec les personnes déjà choisies.
5. **Sélection faite avant le démarrage** : vidée après un démarrage réussi. La scène suivante repart sur « Tout le monde ».

**Retouches (relecture 5.3)** :

6. `DrawParticipantsSection` parcourt une **copie** de la liste (avant le démarrage, `remove` modifie `_pendingParticipants` pendant le `foreach`).
7. **Passage Everyone → Selected pendant une scène** : si la liste est vide, **préremplir avec `Scene.Speakers`, sans le joueur local, dans la même opération sous le verrou** (dans `UpdateSceneSelectionUseCase`, qui reçoit le joueur local) — aucun message d'une personne ayant déjà parlé n'est perdu. Si la liste n'est pas vide, la garder. Déjà en Selected, vider la liste ne préremplit pas.
8. **Source « Ont parlé récemment » avant le démarrage** : `SceneRecorder.RecentBufferSpeakers` — noms distincts du tampon, du plus récent au plus ancien, sans le joueur local (flag isLocal), sans texte, lecture seule. Les personnes déjà choisies sont filtrées dans la fenêtre (la sélection d'avant-démarrage y vit).
9. **Listes de candidats dans un `BeginChild` de hauteur fixe** (~150).

`feat(scenelog): add participant selection`

### Lot 5.4 — Changements de lieu

**BUT** : une scène peut traverser plusieurs lieux. Le journal garde une ligne « changement de lieu », que la lecture (lot 6) et l'export (lot 7) afficheront comme séparateur « — Lieu — ».

**ENTRÉE**
- Nouveau `SceneChannel.PlaceChange`, ajouté EN DERNIER dans l'enum.
- `SceneEntry` normale : Channel = PlaceChange, ChannelIndex = null, Speaker = null, Text = nom du lieu, At = heure du message qui suit. Elle a son propre Id, juste avant celui de ce message.
- Pas de nouveau champ dans `SceneEntry`. `ChatMessageMapper` ne change pas.

**DÉCLENCHEMENT**
- Aucun message système, et `TerritoryChanged` n'écrit rien : il met seulement à jour le nom du lieu en cache dans le plugin (lu aussi au chargement et à la connexion).
- `ChatCaptureService` passe ce lieu (string?) à `Capture`.
- `SceneRecorder` garde `_lastGamePlace`. Quand un message est RÉELLEMENT enregistré et que son lieu diffère, il écrit d'abord PlaceChange, puis le message, sous le même verrou.
- Lieu null ou vide : ignoré, `_lastGamePlace` ne change pas.
- Message en pause, vide ou hors sélection : aucun PlaceChange. Traverser une zone sans rien enregistrer n'écrit donc rien.

**DÉMARRAGE ET TAMPON**
- `Start` reçoit `gamePlace`, le lieu du jeu. Ne pas comparer à `Scene.Place` : le joueur peut le modifier.
- Nouveau champ `Scene.StartGamePlace` (string?), rempli au Start, copié dans `CopyScene`. Null dans les anciens fichiers.
- Au Start, `_lastGamePlace = gamePlace`.
- `BufferedEntry` garde le lieu, en mémoire seulement. À la promotion, même règle que pour un message normal, sur les seules entrées retenues. Si la première vient d'un autre lieu, la scène commence par un PlaceChange.

**REPRISE APRÈS CRASH**
- `_lastGamePlace` = texte du dernier PlaceChange, sinon `StartGamePlace`.
- Si les deux sont absents (ancien fichier), le premier message fixe `_lastGamePlace` sans rien écrire.

**COMPTEURS**
- `EntryCount` ne compte jamais les PlaceChange, aux quatre endroits : Capture et Start, `ResumeInterrupted`, `FinishInterruptedSceneUseCase`, reconstruction dans `FileSceneRepository`.
- Le prochain Id tient compte de TOUTES les entrées.
- PlaceChange n'entre jamais dans Speakers, `RecentBufferSpeakers` ni `OutOfSelectionSpeakers`.

**NETTOYAGE**
- Jamais recollé, jamais HRP, jamais jet. Il interrompt un recollage : ne pas recoller deux messages de part et d'autre.
- Masqué s'il n'est suivi d'aucune ligne visible avant le PlaceChange suivant ou la fin.
- Masqué aussi si son lieu est déjà le dernier affiché (`StartGamePlace` au départ). Exemple : A, puis B sans ligne visible, puis A = aucun séparateur.
- Calcul fait en dernier, après les choix manuels.

**FENÊTRE**
- PlaceChange absent des réglages de canaux : la boucle `Enum.GetValues<SceneChannel>()` de MainWindow doit l'exclure. Même règle pour les canaux à masquer du lot 6.
- Pas d'affichage des séparateurs dans ce lot.

**CORRECTION AU PASSAGE**
- Strings.cs : `SceneChannel.Shout` est libellé « Chuchoter ». C'est « Hurler » (/shout).

**TESTS**
- changement puis message : 2 entrées, Ids continus, EntryCount +1
- trois zones traversées sans message : rien
- pause, hors sélection, lieu null : rien
- tampon sur deux lieux ; première entrée retenue venue d'un autre lieu
- Scene.Place modifié par le joueur : aucun PlaceChange
- reprise avec PlaceChange, sans, et avec un ancien fichier
- les quatre calculs d'EntryCount
- nettoyage : recollage interrompu, lieu sans ligne visible, A-B-A

`feat(scenelog): add place change markers`

### Lot 6.1 — SceneWindow en lecture seule

Découpage du lot 6 validé : **6.1** lecture seule, **6.2** modifications. Tests d'abord.

**Ouverture**
- Bouton « Lire » dans la bibliothèque, et pour la scène en cours.
- Une seule SceneWindow, qui change de scène.

**Contenu**
- Lignes de `SceneCleaner.Clean` : heure locale, nom affiché, texte.
- PlaceChange : séparateur « — Lieu — », sans heure ni nom.
- Locuteur null hors PlaceChange : texte seul, sans nom vide.
- Texte affiché tel quel : jamais interprété comme format ImGui (attention aux « % ») → `TextUnformatted`.
- Recherche dans la scène (texte et nom), sans casse ni accents : réutiliser la normalisation de `SceneLibraryFilter`, ne pas la recopier.
- Bascule « Afficher les lignes masquées » : grisées, à leur place selon l'Id, texte brut et raison en français (Strings.cs).
- Indiquer le nombre de lignes illisibles (IgnoredLines) s'il y en a.

**Données**
- Chargement et nettoyage hors de Draw(), en arrière-plan, sur des copies.
- Numéro de version : un résultat périmé (autre scène, fenêtre fermée) est jeté. Un échec est affiché et mémorisé, sans nouvel essai à chaque image.
- Scène en cours : entrées du disque + PeekPending de CETTE scène, sans doublon d'Id (une entrée peut être écrite mais pas encore acquittée). Lire PeekPending AVANT le disque, sinon une entrée écrite entre les deux lectures disparaît.
- Scène en cours : rafraîchir au plus une fois par seconde, et seulement si de nouvelles entrées existent. Ne pas relire tout le fichier à chaque fois : garder les entrées déjà lues (lecture incrémentale par offset d'octets, `LoadEntriesPageAsync`).
- Scène supprimée pendant la lecture : message clair, pas d'exception.

**Affichage**
- Seules les lignes visibles (dans le viewport) sont dessinées : liste virtualisée. Hauteurs en cache, recalculées si la largeur, la police ou les données changent.
- Scène en cours : suivre le bas seulement si le joueur y est déjà.

**Code et tests**
- Logique pure et testée hors de la fenêtre : fusion disque + file, recherche, insertion des lignes masquées, version périmée (`SceneLog.Domain/Reading/`).
- Aucune modification de scène ni écriture disque dans ce lot.

**Retouches (avant commit, choix 1-5 validés)** :
1. Suivi du bas : `SetScrollY(_totalHeight)` (ImGui borne à l'image suivante), pas `GetScrollMaxY()` (image précédente). Première ouverture de la scène en cours : toujours en bas ; ensuite seulement si le joueur y était.
2. scene.json : scène en cours → copie `Recorder.CurrentScene` (Id vérifié, repli disque sinon) ; autres scènes → ouverture en `FileShare.ReadWrite | FileShare.Delete`. **Découverte de test** : sous Windows, `File.Move(overwrite)` échoue tant qu'un handle est ouvert (même avec Delete) ; `AtomicFile` utilise donc `File.Replace` quand la destination existe (sinon `File.Move`).
3. `ApplyNothing` efface aussi `_error` (le chargement a réussi).
4. Fin de scène : PeekPending lu pour TOUTE scène ; dernier rafraîchissement quand la scène affichée cesse d'être en cours, après le chargement en cours s'il y en a un.
5. Le try couvre lectures + fusion + Clean + BuildRows ; exception journalisée sans texte des messages.
6. Largeur mesurée DANS le BeginChild, avec `AlwaysVerticalScrollbar`.
7. Lignes masquées : nom du locuteur via `DisplayNameResolver` (alias compris), pris en compte dans la recherche ; `BuildRows` par dictionnaire d'Id.

`feat(scenelog): add scene reading view`

### Lot 6.2 — Modifications dans la vue lecture

**ÉCRITURE**
- Un seul use case, `UpdateSceneReadingUseCase(sceneId, Action<Scene>)`, qui ne touche qu'à Overrides, ExcludedSpeakers, ExcludedChannels, Aliases et Cleaning. entries.jsonl n'est jamais modifié.
- Scène active : UpdateCurrentScene puis EnqueueScene. Vérifier l'Id SOUS le verrou, la scène a pu changer.
- Autre scène : même chemin que RenameSceneUseCase (flush, lecture disque, revérification, EnqueueScene, flush).
- Modifications exécutées une par une : deux clics rapides ne doivent pas se perdre.

**LECTURE DES MÉTADONNÉES (SceneWindow)**
- Recorder.CurrentScene seulement si la scène est ACTIVE. Le recorder garde la dernière scène arrêtée : sa copie masquerait les modifications écrites sur le disque. Scène arrêtée : flush, puis disque.
- Après une modification réussie, recalculer la vue même sans nouvelle entrée. Sans relire tout le journal, et sans bouger le défilement.

**CLIC DROIT SUR UNE LIGNE**
- Ligne visible : « Masquer cette ligne ».
- Ligne masquée : « Afficher cette ligne ».
- Ligne avec un choix manuel : « Revenir au choix automatique » (retire l'Override).
- Ligne recollée : le choix s'applique à TOUS ses SourceIds (ajoutés à SceneDisplayRow).
- Si la ligne a un locuteur : « Masquer cette personne » et « Renommer ».
- Identifiant ImGui par PositionId. Le menu garde les Ids et la scène du clic, même si la liste change pendant qu'il est ouvert.

**PANNEAU « OPTIONS DE LECTURE » (repliable, au-dessus des lignes)**
- « Masqués à la lecture » : une case par Scene.Speakers. Préciser que les messages restent enregistrés, pour ne pas confondre avec les participants enregistrés du 5.3.
- Alias : un champ par personne, enregistré à la validation et non à chaque lettre. Vide ou blanc = alias retiré. Clé = Speaker.Key.
- Canaux à masquer : seulement ceux présents dans la scène, jamais PlaceChange.
- « Garder les jets » et « Retirer le texte entre parenthèses ».
- Ces réglages ne concernent que cette scène, pas les réglages par défaut.

**AU PASSAGE**
- Au dernier rafraîchissement d'une scène qui s'arrête, suivre aussi le bas si le joueur y était.

**ERREURS**
- Affichées dans SceneWindow. Boutons désactivés pendant l'opération.

**TESTS**
- scène active, terminée, supprimée entre-temps, devenue inactive
- deux modifications simultanées : les deux sont conservées
- modification d'une scène tout juste arrêtée, puis relecture
- choix manuel sur ligne recollée, puis retour à l'automatique
- alias vide retiré ; entries.jsonl identique à l'octet près

`feat(scenelog): add scene cleaning controls`

**Retouches 6.2 (validées, codées)**
1. Renommer : le clic dans le menu pose un drapeau ; OpenPopup est appelé après le EndPopup du menu, au même niveau que BeginPopupModal (l'identifiant dépend de la fenêtre courante).
2. Cases : cochée = affiché. Titres « Personnes affichées » et « Canaux affichés », texte d'aide adapté.
3. Chargements et modifications séparés dans `SceneViewCoordinator` (Domain, pur, testé sans Dalamud ni ImGui) : un chargement met à jour entrées/offset/illisibles, une modification met à jour la scène ; chacun demande un recalcul avec SON numéro de version, seul le dernier est affiché ; un chargement ne remplace pas la scène si une modification a été lancée ou terminée depuis son départ.
4. Clean + BuildRows en arrière-plan ; seule l'affectation passe par RunOnTick.
5. Brouillon d'alias retiré après une modification réussie (panneau et « Renommer »), conservé en cas d'échec.
6. Panneau dans un BeginChild de hauteur fixe (~220) ; canaux présents recalculés quand les entrées changent (EntriesVersion).
Tests du coordinateur : modification pendant un chargement (entrées ET modification présentes), chargement sans nouvelle entrée pendant une modification, modification pendant le dernier rafraîchissement, deux recalculs (seul le dernier appliqué), changement de scène pendant un recalcul (résultat jeté), chargement périmé, chargement parti après le begin d'une modification (scène périmée ignorée).

**Dernières retouches 6.2 (validées, codées)**
1. Suivi du bas : la demande est portée par SceneViewCoordinator (RequestFollowBottom / FollowBottomRequested), posée au chargement appliqué et consommée SEULEMENT par le recalcul réellement appliqué (TryCompleteRecalc → out followBottom) ; un recalcul périmé ne la consomme pas (conservée pour celui qui le remplace) ; OpenScene l'efface.
2. « Chargement… » affiché tant qu'un chargement OU un recalcul est en cours (_recalcInProgress) ; un recalcul en échec libère l'état.
3. Erreurs séparées : _loadError (chargement/recalcul, effacée par un chargement ou recalcul réussi) et _modError (modification, effacée seulement par une modification réussie).
4. Code mort retiré : SceneReading.IsStaleResult et ses tests.
Tests du suivi : pas de défilement avant la fin du recalcul, suivi conservé si une modification remplace le recalcul du chargement, modification seule sans défilement, changement de scène efface la demande.

### Lot 7.1 — Exporteurs Markdown, HTML, Discord et nom de fichier (Domain pur)

Le § 6 reste la référence. Domain pur : aucune I/O, aucune fenêtre, aucune dépendance ajoutée. Tests d'abord.

**SOURCE**
- Exporter uniquement `CleanedScene.Lines` : jamais une ligne masquée.
- En-tête : titre, date locale, lieu, participants. La liste des participants vient des lignes VISIBLES, avec les noms affichés, pas de `Scene.Speakers` : une personne masquée n'y apparaît pas.
- PlaceChange : séparateur « — Lieu — », sans heure, ni nom, ni canal.
- Locuteur null : texte seul, sans nom vide.

**ALIAS (confidentialité, le plus important)**
- Une seule classe partagée par les trois formats (`AliasReplacer`), appliquée AVANT l'échappement.
- Remplacer dans le texte de TOUTES les lignes le nom complet de chaque personne ayant un alias, pas seulement celui du locuteur : une emote peut citer quelqu'un d'autre.
- « Nom@Monde » est remplacé en entier : le monde ne doit pas rester.
- Un seul passage, noms les plus longs d'abord, sur des mots entiers. Un alias contenant le nom d'un autre n'est pas remplacé à nouveau.
- Deux personnes de même nom sur deux mondes : utiliser le monde s'il est dans le texte, sinon le locuteur de la ligne si c'est l'une d'elles. Sinon, prendre l'alias de l'une plutôt que laisser le vrai nom.
- Sans alias et sans IncludeWorld : « Nom@Monde » d'une personne connue devient « Nom ».
- Un prénom seul écrit par un joueur n'est pas remplacé (on ne matche que le nom complet) ; le lot 7.2 l'indiquera dans la fenêtre.

**LIGNES « VOUS… »**
- StandardEmote et Random sans le nom du locuteur dans le texte : « DisplayName — texte ». Test fait sur le texte d'origine, AVANT le remplacement par l'alias. Rien à préfixer si Speaker est null.

**MARKDOWN ET DISCORD**
- Échapper aussi le contenu des noms, alias, titres et lieux.
- Échapper en plus « ~ » et « | » (barré et spoiler de Discord).
- Une ligne sans locuteur ne doit pas devenir un titre, une liste ou une citation (#, -, +, >, « 1. » en tête).
- Un retour à la ligne dans un texte devient une espace.

**DÉCOUPE DISCORD**
- 1 900 caractères au maximum, U+200B et échappements compris.
- Ne jamais couper une paire de substitution (emoji) ni une séquence d'échappement. Sans espace où couper, couper quand même.
- Une ligne coupée garde sa mise en forme : refermer puis rouvrir _ ou **, répéter « > ».
- Aucun bloc vide.

**STYLE JOURNAL**
- Le Domain ne connaît pas Strings.cs : passer les libellés de canaux au constructeur. Libellés courts, propres à l'export (« Linkshell », pas « Linkshell (1 à 8) »).

**TESTS**
Ceux du § 7 (fichiers de référence pour chaque format et style, `<script>` dans un message et dans un nom, `@everyone`, `*` en nombre impair, ligne de 5 000 caractères, titres `CON`, `a/b:c`, vide, alias : le vrai nom n'apparaît nulle part), plus : personne masquée absente de l'en-tête, alias d'une personne citée par une autre, « Nom@Monde » avec alias, deux homonymes, alias contenant un autre nom, emoji à la limite d'un bloc, scène sans aucune ligne visible. Noms inventés uniquement dans les fichiers de référence.

`feat(scenelog): add markdown, html and discord exporters`

**Retouches 7.1 (validées, codées)**
1. Fuite du vrai nom : le pattern reconnaît « Nom » suivi éventuellement de « @ » + lettres, décision au remplacement — monde connu → personne exacte (alias, ou nom selon IncludeWorld) ; monde inconnu + au moins un alias pour ce nom → le tout remplacé par l'alias, monde compris ; « Nom@ » sans monde → traité comme « Nom ».
2. Homonymes : locuteur de la ligne parmi eux SANS alias → son nom est gardé (ne jamais attribuer l'alias d'un autre) ; l'alias « de l'un d'eux » ne sert que si le locuteur n'est aucun d'eux.
3. Ordre du préfixe « Vous… » : tester le nom sur le texte d'origine → remplacer les alias → ajouter le préfixe.
4. Titre et lieu : remplacement d'alias aussi (titre HTML compris) ; `PreparedExport.Title` expose le titre remplacé pour le nom de fichier du lot 7.2.
5. Citations en style Journal : « > » en début de ligne, devant le préfixe (« > [20:48] [Dé] … »), Markdown et Discord.
6. Détails : ligne sans locuteur — protéger aussi « * » + espace et « 1) » ; découpe Discord — suivre l'italique « *…* » joueur et ne pas couper entre les deux étoiles de « ** » ; ExportFileName — ne pas couper un emoji à 80 caractères, retirer les espaces en tête.
Références .md/.txt corrigées à la main (lignes de citation Journal), pas régénérées.

### Lot 7.2 — ExportWindow, enregistrement, copie

**OUVERTURE**
- Bouton « Exporter » dans la bibliothèque et dans SceneWindow, scène en cours comprise (l'export prend l'état du moment).
- Une seule ExportWindow, qui change de scène.

**LOGIQUE (Domain, testée)**
- `PrepareSceneExportUseCase(sceneId, format, options)` : lit les entrées et les métadonnées, nettoie, exporte. Retourne le texte, le nom de fichier et, pour Discord, les blocs.
- Mêmes règles que SceneWindow : PeekPending avant le disque, copie mémoire seulement si la scène est active, sinon flush puis disque. Lecture mise en commun (`SceneSnapshotReader`) plutôt que recopiée.
- Nom de fichier : titre après remplacement des alias (`PreparedExport.Title`).
- Aucune modification de la scène.
- Les exporteurs gagnent `ExportPrepared(PreparedExport)` (interface § 6 étendue) pour éviter une double préparation ; `Export(scene, cleaned, options)` reste et délègue.

**ENREGISTREMENT**
- Interface `ISceneExportWriter` dans le Domain, implémentation dans le plugin. UTF-8 sans BOM, écriture atomique (AtomicFile).
- `FileDialogManager` : instancié par le plugin (`new FileDialogManager()`, pas un service injectable — vérifié par réflexion et dans les sources). `SaveFileDialog(title, filters, defaultFileName, defaultExtension, callback[, startPath, isModal])`, callback `Action<bool, string>` (isOk, chemin) ; annuler = isOk false, aucun message d'erreur. `Draw()` appelé à chaque image, même fenêtre masquée.
- **Confirmation d'écrasement : ABSENTE du dialogue Dalamud** (`SaveFileDialog` passe `ImGuiFileDialogFlags.None`, vérifié dans FileDialogManager.cs ; le popup « Would you like to Overwrite it ? » de FileDialog.UI.cs n'apparaît qu'avec le flag `ConfirmOverwrite`). Confirmation propre à ExportWindow avant d'écrire si le fichier existe.
- Le contenu enregistré est celui affiché au moment du clic, même si une option change pendant que le dialogue est ouvert.
- Rouvrir dans le dernier dossier utilisé (Configuration.LastExportDirectory) ; s'il n'existe plus, Documents.

**FENÊTRE**
- Format (Markdown, HTML, Discord), style (Récit, Journal), en-tête, monde. Par défaut : Markdown, Récit, avec en-tête, sans monde.
- Tout changement régénère en arrière-plan, avec un numéro de version (`LatestResult<T>`) : seul le dernier résultat est affiché. « Enregistrer » et « Copier » désactivés pendant ce temps.
- Aperçu : 200 premières lignes au plus, zone défilante, mention « aperçu limité » si besoin. TextUnformatted.
- HTML : l'aperçu montre la version Markdown (`PreviewText`), avec la mention que la mise en page se voit dans le navigateur.
- Markdown et HTML : « Copier tout ». Discord : un bouton par bloc (« Copier 1/4 »…), marque sur les blocs copiés, effacée si le texte change.
- Message permanent : les alias remplacent les noms complets, mais un prénom ou un surnom écrit par un joueur reste tel quel.
- Aucune ligne visible : le dire et désactiver les boutons.
- Succès et erreurs affichés dans la fenêtre. Jamais le contenu dans le log.

**DÉCOUPE DISCORD (sécurité)**
- CutLine : si le reste n'est pas strictement plus court que la ligne, couper sans refermer ni rouvrir la mise en forme. Un texte rempli d'étoiles mal appariées ne doit jamais provoquer de boucle sans fin. FindCut garantit cut ≥ 1.

**TESTS**
- scène active avec entrées en file ; scène arrêtée ; scène supprimée
- nom de fichier avec alias dans le titre
- options changées pendant la génération : seul le dernier résultat
- écriture réelle dans un dossier temporaire, écrasement compris
- découpe : 5 000 caractères de « * ** » mélangés, blocs ≤ 1 900 et fin garantie

`feat(scenelog): add export window and file saving`

**Fix 7.2 (extension perdue à l'enregistrement)** — `fix(scenelog): keep file extension on export`
1. Le nom par défaut passé au dialogue est le nom COMPLET, extension comprise (avec les filtres à accolades, FileDialog n'ajoute jamais l'extension ; un filtre simple couperait le nom au dernier point).
2. Au retour du dialogue, `ExportFileName.EnsureExtension(path, extension)` (Domain pur) ajoute l'extension si absente (casse ignorée), AVANT File.Exists et l'écriture.
3. `ExportFileName.SanitizeTitle` réduit les espaces multiples à une seule (« DEMO : la nuit » → « DEMO la nuit »).
Tests : sans extension, avec, « .HTML », nom contenant un point, pour les trois formats ; espaces multiples.

### Lot 8 — Revue de l'interface

Découpage : **8.1** fenêtre principale ; **8.2** participants et réglages ; **8.3** lecture ; **8.4** export ; **8.5** aperçu HTML mis en forme (facultatif).

**RÈGLES DU LOT 8**
- Présentation uniquement : aucun use case, stockage ou capture modifié.
- Toutes les fonctions actuelles restent accessibles.
- Pas de BeginTabBar, pas d'emoji. Icônes : FontAwesome.
- Couleurs communes dans une seule classe (UiColors). Tailles dans Draw() multipliées par ImGuiHelpers.GlobalScale ; NE PAS remettre le facteur sur Size/SizeConstraints du constructeur : Window l'applique déjà (WindowHost.cs).
- Bouton principal rouge foncé (#9B2C31), un seul par écran.
- Une popup s'ouvre au même niveau d'identifiants que son BeginPopup. Depuis un menu, poser un drapeau et l'ouvrir après EndPopup.

### Lot 8.1 — Fenêtre principale

Structure, de haut en bas : erreurs et rappel (comme aujourd'hui) ; [Enregistrement] [Bibliothèque] [Réglages] ; bandeau de la scène en cours, s'il y en a une, sur les TROIS onglets ; contenu de l'onglet.

1. **Onglets** — boutons gérés à la main. L'actif : texte blanc, trait rouge dessous. OpenSettings ouvre toujours Réglages. Ouvrir Bibliothèque recharge la liste. Le bouton « Actualiser » devient une icône à côté de la recherche.
2. **Bandeau** — [point rouge] 00:42 Titre, 128 lignes [Lire] [Exporter] [Pause] [Arrêter]. En pause : point gris, « En pause », [Reprendre] à la place de [Pause]. Même calcul de durée que l'indicateur DTR, sans le recopier (fonction partagée). Titre long coupé par « … », boutons toujours visibles à droite.
3. **Onglet Enregistrement, sans scène en cours** — scènes interrompues en haut sur fond ambre, SEULEMENT s'il y en a (titre, nombre de lignes, [Reprendre] [Terminer]) ; Titre et Lieu côte à côte, libellés au-dessus des champs ; Participants : section actuelle inchangée (lot 8.2) ; case du tampon « J'ai oublié de démarrer : reprendre les {0} dernières minutes ({1} messages) », masquée si le tampon est vide (démarrer sans le reprendre) ; « Démarrer l'enregistrement » bouton principal pleine largeur ; en bas « Dernière scène » (titre, nombre de lignes, [Lire] [Exporter]), masqué s'il n'y en a aucune. Avec une scène en cours : la section des participants seule.
4. **Onglet Bibliothèque** — recherche et dates sur une ligne ; BeginTable : Date, Titre, Lieu, Lignes, Actions (en-tête fixe, défilement, toute la hauteur restante, colonnes redimensionnables) ; date courte (jj/mm/aaaa), heure au survol ; textes longs coupés, complets au survol ; point rouge devant la scène en cours ; Actions : [Lire] [Exporter] et icône « … » ouvrant un menu (Renommer, Supprimer en rouge), mêmes blocages qu'aujourd'hui avec le motif au survol ; Renommer dans une popup (titre, lieu) et non plus dans la liste ; dossiers illisibles signalés sous le tableau.
5. **Taille** : 760 x 600 par défaut, 560 x 420 au minimum, 1600 x 1200 au maximum.

**TESTS** — logique pure hors fenêtre : dernière scène à proposer (la plus récente terminée), texte du bandeau (en cours, en pause, plus d'une heure).

`feat(scenelog): redesign main window`

### Lot 8.2 — Participants et réglages

Présentation uniquement, avec UiTheme et UiColors. UiTheme porte le thème commun (Push/Pop autour du Draw, AlignRight, Radio dessiné à la main) ; UiColors porte toutes les couleurs.

**Finitions 8.1** — 12 px sous les onglets et sous le bandeau ; table avec `ImGuiTableFlags.NoBordersInBody` (Resizable force des traits verticaux ; BordersInnerH conservé, traits horizontaux à vérifier en jeu, sinon redessinés au draw list) ; séparateur de « Dernière scène » tracé aux marges du contenu (helper HSeparator).

**1. Qui enregistrer ?** — libellé #B9B9C2 puis deux boutons radio « Tout le monde » / « Seulement les participants choisis » (UiTheme.Radio, dessiné à la main) qui remplacent la liste déroulante : sur UNE ligne pendant une scène, l'un sous l'autre avant le démarrage. Comportement inchangé : passer en « choisis » pendant une scène préremplit la liste.

**2. Deux colonnes** (seulement en « participants choisis ») — deux BeginChild de même largeur, fond #1B1B1E, marges 14 x 12, 14 px entre les deux. Gauche « Enregistrés (N) » : première ligne TOUJOURS le joueur local (avec « vous », sans bouton, comptée dans N, même absent de la liste ou inconnu hors connexion → ligne « Vous »), puis chaque participant (nom, monde #B9B9C2, « Retirer » à droite), pied fixe « Les autres messages ne sont pas gardés. ». Droite « Ajouter » : trois boutons de source « Ont parlé » / « Autour » / « Équipe » (un seul actif, fond #5B5B64, « Ont parlé » par défaut) ; Ont parlé = RecentBufferSpeakers avant le démarrage, OutOfSelectionSpeakers pendant la scène ; Autour et Équipe lus sur le fil du jeu AU CLIC (source ou icône Actualiser), jamais à chaque image, distance affichée pour Autour ; recherche au-dessus de la liste pour les trois sources (sans accents, nom et monde) ; chaque personne : nom, monde, « Ajouter » à droite, déjà choisis exclus ; liste vide : « Personne à ajouter. » ; pendant une scène sous « Ont parlé » : « Leurs messages passés ne sont pas récupérables. ». Chaque ligne : AlignTextToFramePadding, trait fin dessous, nom long coupé avec le nom complet au survol ; les listes défilent, titres et textes du bas fixes. Hauteur : tout l'espace restant, 200 px au minimum ; avant le démarrage, ReservedBottomHeight réserve la case de rattrapage, le bouton « Démarrer » et « Dernière scène » (hauteurs EXACTES, ItemSpacing.Y compris — VSpace = Dummy de 14 px + ItemSpacing.Y), plus 2 px anti-arrondi : aucune barre de défilement à 760 x 600.

**3. Réglages** (zone défilante) — « Canaux enregistrés » : les trois groupes EMPILÉS, chacun avec son sous-titre #B9B9C2 puis ses cases dans un BeginTable de 3 colonnes de même largeur (SizingStretchSame) — PAS de placement manuel au SetCursorPos (ne vaut que pour l'élément suivant, les cases se superposaient). « Autour de vous » : Dire, Émote, Émote standard, Crier, Hurler, Jet de dés ; « Groupes » : Équipe, Alliance, Compagnie libre, Linkshell, Inter-serveurs ; « Privé : ces messages peuvent être confidentiels » : Chuchotement reçu, Chuchotement envoyé (remplace l'avertissement tells). SettingsModel (pur, testé) porte les groupes : tout canal de l'enum sauf PlaceChange doit y figurer une seule fois, sinon le test échoue. Largeur de contenu plafonnée à 760 px (à l'échelle) pour les tables, le curseur et les textes d'aide. « Rattrapage en cas d'oubli » : curseur 0 à 60 avec format « %d min » dans le curseur (pas de texte de valeur en double), aide « Permet de reprendre le début d'une scène si vous démarrez en retard. 0 pour désactiver. Réduire la durée efface les messages les plus anciens. ». « Nettoyage des nouvelles scènes » : les deux cases. 12 px avant et après chaque séparateur entre les trois parties ; titres en blanc, sous-titres et aides #B9B9C2.

**Identifiants** — lignes de participants identifiées par Speaker.Key (« Nom@Monde »), pas par le nom affiché : deux homonymes de mondes différents ne partagent plus le même identifiant ImGui.

**TESTS** (logique pure, hors fenêtre) — ParticipantsModel : lignes de gauche (joueur local présent sans doublon et compté dans N, absent → ligne quand même, inconnu hors connexion → « Vous ») ; candidats (déjà choisis exclus via Speaker.Matches, recherche sans accents ni casse sur nom et monde) ; PlayerCatalog aligné (recherche sans accents, monde). SettingsModel : trois groupes, tout canal sauf PlaceChange dans un groupe une seule fois, PlaceChange nulle part, titres et libellés non vides.

`feat(scenelog): redesign participants and settings`

### Lot 8.3 — Fenêtre de lecture

UiTheme et UiColors comme MainWindow (Push/Pop autour du Draw, marges 16 x 12 en PreDraw/PostDraw, BgAlpha 0.97, fond #131315). NE PAS TOUCHER : SceneViewCoordinator, chargement, recalcul, suivi du bas, UpdateSceneReadingUseCase.

**1. Disposition** — en-tête, puis deux zones : les lignes à gauche, le panneau d'options à droite. Taille par défaut 980 x 660, minimum 620 x 420 (pas de facteur GlobalScale sur Size/SizeConstraints : Window l'applique déjà).

**2. En-tête** — titre en blanc (tronqué si trop long), point rouge + « (en cours) » si la scène est active ; dessous « 20/12/2026, Taverne du Quai, 404 lignes » en #B9B9C2. À droite : recherche (230 px, aide « Rechercher »), « Options » (fond #5B5B64 si le panneau est ouvert), « Exporter » en rouge principal. Dessous, seulement si besoin : erreurs, lignes illisibles.

**3. Panneau d'options** — 290 px, fond #1B1B1E, défilant, ouvert par défaut (remplace le panneau repliable). Dans l'ordre : « Montrer les lignes masquées (N) » (N = SceneReading.CountHidden) ; « Personnes et alias » : une ligne par personne avec la case (cochée = affichée), la pastille de sa couleur (SpeakerColors) et le champ d'alias — le vrai nom sert de texte d'aide, l'alias sauvegardé est affiché en petit au-dessus du champ ; alias enregistré en quittant le champ ou avec Entrée (IsItemDeactivatedAfterEdit), seulement s'il a changé, Échap annule ; « Canaux » : cases sur deux colonnes (BeginTable), seulement ceux présents, jamais PlaceChange ; « Nettoyage » : les deux cases actuelles ; en bas : « Pour cette scène seulement. Rien n'est effacé. ».

**4. Lignes** — colonne d'heure fixe en #B9B9C2, puis le texte ; les lignes suivantes d'un long message s'alignent sous le texte (wrap à textX + TextWidth), pas sous l'heure. Nom en couleur : toute la ligne dessinée en blanc avec retour à la ligne, puis le nom redessiné par-dessus avec AddText à la même position (pas si le nom est plus large que la ligne). 8 px entre les lignes. Fond #2C2C31 au survol (IsMouseHoveringRect sur tout le rectangle de la ligne) et tant que le menu de la ligne est ouvert. Ligne masquée : grisée, raison à la fin en #B9B9C2 (badge en bas à droite, largeur réservée dans TextWidth). Changement de lieu : centré. Le calcul des hauteurs suit exactement ce dessin : ComputeLayout est l'UNIQUE source de vérité pour EnsureHeights et DrawRow (cache de RowLayout par PositionId).

**5. Texte des lignes, comme à l'export** — parole « Nom : texte », emote « Nom texte », émote standard et /random (texte seul, « Nom — » plié si le nom est absent du texte d'origine), jet STS « Nom — texte », locuteur null : texte seul ; alias remplacés dans le nom ET dans le texte. Règle EXTRAITE d'ExportPreparer dans LineTextPreparer (Domain.Export, partagé) + SceneRowText (Domain.Reading) — sans la recopier ; RollDetector gagne une surcharge (canal, texte). Les exports ne changent pas (tests ExportPreparer + références intactes).

**6. Couleurs des personnes** — huit couleurs distinctes dans UiColors/SpeakerColors, contraste WCAG ≥ 4,5 sur #131315 (testé). Attribution selon la position dans Scene.Speakers (par Speaker.Key) : masquer ou filtrer ne change pas les couleurs des autres ; au-delà de 8, la palette cycle ; locuteur inconnu : repli stable dérivé de la clé ; null : pas de couleur. Même couleur dans la liste et dans le panneau.

**7. Menu clic droit** — « Masquer cette ligne » / « Afficher cette ligne », « Revenir au choix automatique », « Masquer {nom} » / « Afficher {nom} » (selon l'état d'exclusion au clic), « Donner un alias à {nom} ». Sur une ligne raccourcie (`IsShortened`), « Afficher le texte d'origine » apparaît directement sous « Masquer cette ligne » et appelle `ShowLines` avec tous les Ids du clic ; l'état est capturé au clic comme le reste du menu. Les popups s'ouvrent AU NIVEAU DE LA FENÊTRE (drapeau posé dans la zone des lignes, OpenPopup après le EndChild) : elles s'affichent aussi quand la liste devient vide.

**TESTS** (logique pure) — SceneRowTextTests : texte de chaque type de ligne, avec et sans alias (nom ET texte), locuteur null, raison des masquées ; SpeakerColorsTests : 8 couleurs distinctes, contraste ≥ 4,5, attribution par position, stabilité quand une personne est masquée ou un canal filtré, cycle au-delà de 8, locuteur inconnu stable, null ; CountHidden.

**Retouches 8.3** — (1) emote : espace ajoutée entre nom et texte si le texte n'en commence pas par une (TextSanitizer la retire à la capture), même règle que EmoteText de MarkdownRender, testée dans les deux cas ; (2) panneau : toujours le VRAI nom sur la ligne de la case, monde en #B9B9C2 si homonyme (PersonNameLabel, testé), plus d'alias au-dessus du champ, texte d'aide « Alias » ; (3) popup « Donner un alias » : vrai nom + monde indiqués, Entrée valide, Échap annule, champ actif à l'ouverture (SetKeyboardFocusHere) ; (4) AliasReplacer appliqué au titre et au lieu du sous-titre de la lecture, comme à l'export ; (5) recherche dans le texte AFFICHÉ (SceneRowText.Format, alias compris) via la surcharge FilterRows(rows, query, displayedText) ; (6) repli SpeakerColors : hash stable FNV-1a sur les caractères au lieu de GetHashCode (verrouillé par un test) ; (7) tests d'alias de bout en bout (AliasEndToEndTests) : SetAlias → SceneViewCoordinator → SceneCleaner → BuildRows → SceneRowText.Format, avec parole, emote sans espace de tête, émote standard, /random, jet STS, ligne masquée et deux homonymes — alias posé (vrai nom absent partout), alias retiré (il revient), alias sur un seul homonyme (l'autre garde son nom, même dans son texte).

`feat(scenelog): redesign reading window`

### Lot 8.4 — Fenêtre d'export

UiTheme et UiColors comme les deux autres fenêtres (Push/Pop autour du Draw, marges 16 x 12 en PreDraw/PostDraw, BgAlpha 0.97). NE PAS TOUCHER : les exporteurs, la découpe Discord, SceneExportWriter, les fichiers de référence. Seule extension Domain autorisée : exposer le titre préparé (alias remplacés) dans `PreparedSceneExport` (`Title`, rempli depuis `PreparedExport.Title`).

**1. Disposition** — titre de la scène en haut (alias remplacés, tronqué avec le complet au survol), puis panneau de réglages de 250 px à gauche (fond #1B1B1E, défilant) et résultat à droite ; pied de fenêtre TOUJOURS visible. Défaut 980 x 660, minimum 620 x 420 (pas de facteur GlobalScale sur Size/SizeConstraints).

**2. Réglages (à gauche, défilant)** — « Format » : radios UiTheme.Radio « Page web (HTML) » (PAR DÉFAUT), « Discord », « Markdown » ; « Style » : « Récit », « Journal, avec les heures » ; « Contenu » : cases « Titre et participants », « Monde des personnages » ; séparateurs entre les trois parties. En bas, encadré ambre (fond #3A2C10, texte #FFDF9B, dessiné au draw list avec hauteur mesurée par CalcTextSize) : « Les noms complets sont remplacés par les alias. Un prénom écrit dans un message reste visible. »

**3. Aperçu (HTML et Markdown)** — toute la place disponible, AVEC retour à la ligne (PushTextWrapPos explicite), TextUnformatted. « Aperçu du début » au-dessus si le texte dépasse 200 lignes ; en HTML, garder la mention sur la mise en page. Découper le texte UNE fois à l'application d'un résultat (ExportWindowModel.PreviewLines + cache), pas à chaque image. Pendant une génération : garder l'ancien aperçu grisé (Alpha 0.45) avec « Génération… » au-dessus, pas d'écran vide.

**4. Blocs Discord** — au-dessus : « 6 messages à coller dans l'ordre » (« 1 message à coller » au singulier, ExportWindowModel.BlocksToCopyLabel). Liste défilante, une ligne par bloc : « 3 / 6 », début du texte coupé par « … » (ExportWindowModel.BlockPreview : marques `** _ > \` et U+200B retirées, AFFICHAGE SEUL — le texte copié ne change pas, coupe sans casser une paire de substitution), « Copié » en vert (#7EE2B8, UiColors.CopiedGreen) si fait, puis « Copier » / « Recopier » à droite (AlignRight). Premier bloc non copié mis en avant : fond #2C2C31 (ExportWindowModel.FirstUncopiedBlock) et bouton rouge principal. Marques de copie effacées si le texte change.

**5. Pied de fenêtre (toujours visible)** — HTML et Markdown : à droite « Copier » puis « Enregistrer sous… » en rouge principal. Discord : « 2 messages copiés sur 6 » à gauche (ExportWindowModel.CopiedCountLabel, accord singulier/pluriel), « Enregistrer en .txt » à droite (couleurs normales : le bouton principal est le « Copier » du premier bloc). Messages à gauche : « Copié. », « Enregistré : nom du fichier », erreurs — texte long coupé par « … », complet au survol. Aucune ligne visible : le dire à la place de l'aperçu, boutons désactivés. Boutons désactivés pendant une génération, une sauvegarde ou une demande d'écrasement.

**6. Écrasement** — bande ambre au-dessus du pied : « « Titre.html » existe déjà. » [Annuler] [Remplacer], chemin complet au survol. Si la fenêtre a été fermée pendant le choix du fichier, la ROUVRIR (IsOpen = true dans le callback du dialogue) : sinon la demande est invisible et rien n'est enregistré. Changer de scène ou d'option n'efface PAS la demande (elle garde son contenu et son chemin — ne pas la vider dans OpenScene). Boutons d'enregistrement désactivés tant qu'elle est affichée.

**TESTS** (logique pure, hors fenêtre — ExportWindowModelTests) — premier bloc à copier (aucun, certains, tous copiés) ; début d'un bloc (gras, italique, citation, backslash, U+200B, bloc vide, texte court inchangé, emoji à la coupe non cassé) ; limite de l'aperçu (200 et 201 lignes) ; textes « 1 message » / « 6 messages » et « 1 message copié sur 6 » / « 2 messages copiés sur 6 ».

`feat(scenelog): redesign export window`

**Retouches 8.4** — (1) pied invisible : UiTheme gagne `AlignRightNewLine` (SANS SameLine, pour commencer une ligne à droite quand rien n'a été dessiné avant) ; `AlignRight` documenté « nécessite un élément déjà dessiné sur la ligne » ; le pied l'utilise quand il n'a ni compteur ni message (tous les autres appels vérifiés : ils ont un élément avant) ; (2) BlockPreview : retours à la ligne remplacés par une espace, espaces multiples réduites à une, « # » de tête retirés (en-tête Markdown) — tests en-tête de scène, lignes vides, ligne unique ; (3) lignes des blocs Discord : marge intérieure 10 x 8 fond compris, 6 px entre les lignes, fond #1B1B1E pour les lignes normales et #2C2C31 pour le bloc mis en avant ; (4) texte coupé : une seule fonction, MainWindowModel.FitText (recherche binaire), avec protection des paires de substitution (emoji) ajoutée et testée — Ellipsize d'ExportWindow supprimé ; (5) DrawResultArea copie _generating dans une variable locale (une seule lecture pour le Push et le Pop).

### Lot 8.5 — Aperçu HTML mis en forme (facultatif)

BUT : en HTML, l'aperçu montre du Markdown brut (** et _). Le remplacer par un rendu proche de la page. Markdown garde son texte brut (c'est le contenu réel du fichier). Discord ne change pas.

**1. SOURCE** — `PreparedExport` exposé dans `PreparedSceneExport` (`Prepared`) + aperçu construit DEPUIS lui (`HtmlPreview`, construit dans le use case quand le format est HTML) : mêmes alias, mêmes lignes et même en-tête que le fichier. Ne jamais relire ni analyser le HTML. Plus de Markdown généré pour le format HTML (l'aperçu Markdown brut est le texte lui-même ; `PreviewText` supprimé du record).

**2. MODÈLE PUR** (Domain/Export, testé) : `ExportPreviewBuilder` — transforme un `PreparedExport` en éléments (`ExportPreviewElement`) : type (titre, date et lieu, participants, ligne, citation, lieu), préfixe (« [HH:mm] [Canal] » en Journal, "" sinon), nom (null s'il n'y en a pas) et index de couleur (0-7, cycle, -1 sans nom), texte. Texte composé comme dans HtmlExporter : « Nom : texte », « Nom texte » avec espace garantie (règle partagée `LineTextPreparer.EmoteText`), « Nom — texte » en citation pour les jets. 200 lignes de scène au plus (`MaxSceneLines`), indicateur de troncature ; l'en-tête ne compte pas et suit les mêmes conditions que le HTML (déduit de Date, titre non blanc, participants non vides).

**3. COULEURS** — attribution selon l'ordre d'apparition des noms affichés extraite d'HtmlExporter dans `ExportNameColors.ByAppearance` (fonction partagée, HTML inchangé). Palette sombre définie UNE fois dans `ExportNamePalette.DarkRgb` (uint 0xRRGGBB) : le CSS d'HtmlExporter est construit depuis elle et l'aperçu l'utilise via `UiColors.FromHex`. --n6 passe de #d2a8ff (identique à --n1) à **#ff9bce** ; corrigé À LA MAIN dans les deux références .html (ligne @media dark uniquement), rien d'autre.

**4. DESSIN** (`ExportHtmlPreviewView`, plugin) — titre : SetWindowFontScale(1.3f) remis à 1 aussitôt après (mesure comprise) ; date/lieu/participants #B9B9C2 ; lignes : texte entier en blanc avec retour à la ligne puis préfixe #B9B9C2 et nom en couleur redessinés par-dessus via `UiTheme.DrawWrappedTextWithHead` (technique extraite de SceneWindow, partagée — affichage de la lecture inchangé, SceneWindow refactoré dessus) ; pas de redessin si préfixe + nom plus larges que la ligne ; citation (jets) : fond #1B1B1E, trait vertical 3 px à gauche, texte décalé de 14 px ; changement de lieu centré #B9B9C2 ; émote standard : texte normal (pas d'italique, pas de police en plus) ; 10 px entre les éléments ; hauteurs calculées une fois puis seulement si résultat/largeur/police changent (cache par référence de preview + largeur + font), hauteur totale réservée par Dummy, seuls les éléments visibles dessinés ; TextUnformatted partout.

**5. TEXTES** — au-dessus : « Aperçu », ou « Aperçu des 200 premières lignes » si tronqué (Strings ExportPreviewLabel / ExportPreviewTruncatedLabel) ; mention « mise en page dans le navigateur » retirée (ExportHtmlPreviewNote supprimé) ; pendant une génération : ancien aperçu grisé, comme avant.

**6. BANDE AMBRE** (finition 8.4) — WindowPadding 12 x 8 poussé avant le BeginChild (pattern du bandeau de MainWindow : PopStyleVar après EndChild), elle hérite sinon de 16 x 12 et son contenu est trop bas.

**TESTS** (`ExportPreviewBuilderTests`, 20 tests) — chaque type de ligne en Récit et Journal (parole, emote avec/sans espace de tête, émote standard, jet STS, /random, locuteur null, changement de lieu) ; couleurs selon ordre d'apparition ; en-tête présent/absent, scène sans lieu, titre vide, sans participants ; 200 et 201 lignes avec en-tête non compté ; alias (vrai nom absent de tout élément, via ExportPreparer) ; mêmes index de couleur dans l'aperçu et dans le HTML avec 9 personnes (regex sur les span cN, 9e = index 0) ; palette sombre : 8 couleurs toutes différentes, contraste ≥ 4,5 sur #131315 (SpeakerColors.ContrastRatio). Tests du use case mis à jour (HtmlPreview construit depuis Prepared, null hors HTML).

`feat(scenelog): add formatted html preview`

---

## 7 bis. Refactoring architecture (R1 à R6, avant publication)

### A. LE PRINCIPE

PROBLÈME ACTUEL
- Plugin crée tout ET expose tout. Chaque fenêtre reçoit Plugin en entier :
  on ne sait pas de quoi elle dépend, et on ne peut pas la tester.
- Les fenêtres mélangent dessin, état, chargements et appels aux use cases.

CIBLE : quatre rôles, un seul par classe

1. CONTENEUR (MainDiContainer) : le seul endroit où l'on fait « new » sur un
   service, un repository, un use case ou un view model. Il ne contient
   aucune logique.
2. VIEW MODEL : l'état et les actions d'UNE vue. Il reçoit dans son
   constructeur les use cases dont cette vue a besoin, et rien d'autre.
   Ni ImGui, ni type Dalamud : il se teste sans le jeu.
3. VUE (fenêtre ou onglet) : elle dessine l'état du view model et appelle ses
   actions. Pas de use case, pas de Task.Run, pas de règle métier. Elle ne
   garde que l'état purement graphique : popup ouverte, défilement, cache de
   hauteurs.
4. PLUGIN : point d'entrée Dalamud. Il crée le conteneur et les fenêtres,
   branche les événements et libère tout. Il n'expose aucun use case.

SENS DES DÉPENDANCES
   Vue -> ViewModel -> Use cases (Domain) -> interfaces du Domain
   Jamais dans l'autre sens. Un view model ne connaît pas sa vue.

EXEMPLE (forme visée en R2, NE PAS le coder en R1)

   // View model : dépendances visibles, aucun type Dalamud.
   public sealed class ExportViewModel : IDisposable
   {
       public ExportViewModel(
           Guid sceneId,
           string title,
           IPrepareSceneExportUseCase prepareExport,
           ISceneExportWriter writer,
           IMainThread mainThread,
           ISceneLogLogger logger) { ... }

       public ExportFormat Format { get; private set; }
       public bool IsGenerating { get; private set; }
       public PreparedSceneExport? Result { get; private set; }
       public string? Error { get; private set; }

       public void ChangeFormat(ExportFormat format) { ... }
   }

   // Vue : lit l'état, appelle les actions.
   if (UiTheme.Radio("##html", "Page web", vm.Format == ExportFormat.Html))
       vm.ChangeFormat(ExportFormat.Html);

DURÉE DE VIE
- Fenêtre principale et onglets : un view model chacun, créé au démarrage.
- Lecture et Export : un NOUVEAU view model à chaque scène ouverte. L'ancien
  est libéré. On n'a donc plus à remettre vingt champs à zéro dans
  OpenScene, et un résultat en retard arrive dans l'ancien view model, qui
  l'ignore.

LA FACTORY
- IPluginFactory : tout ce que Plugin demande au démarrage.
- IViewModelFactory (à partir de R2) : uniquement la création des view
  models. C'est la seule factory qu'une fenêtre peut recevoir, et seulement
  si elle crée un view model par scène (Lecture, Export).
- MainDiContainer implémente les deux.

### B. RÈGLES POUR LES SIX LOTS

- Modèle à suivre : STSPlugin/Di (IPluginFactory, MainDiContainer), écrit à
  la main, méthodes Make…(), singletons créés à la première demande avec ??=.
  Pas de package d'injection. Ne PAS imiter STSPlugin/Plugin.cs ni ses
  fenêtres : ils ont le défaut qu'on corrige ici.
- Ne jamais passer Plugin ni IPluginFactory à une vue, un view model ou un
  service. Chaque classe reçoit ses dépendances une par une.
- Les services ne lisent plus Plugin.Framework, Plugin.Log, etc. : ils les
  reçoivent dans leur constructeur.
- L'état d'un view model n'est modifié que sur le fil du jeu. Un travail en
  arrière-plan revient par IMainThread.
- Une fenêtre assemble des vues ; chaque vue reçoit son view model et garde son
  propre état graphique. R4 et R5 suivront ce modèle.
- Déplacer le code sans le réécrire. Comportement identique en jeu.
- Aucun test existant supprimé ni affaibli.
- Commentaires : expliquer POURQUOI quand ce n'est pas évident. Ne plus
  écrire de numéro de lot ou de retouche dans le code.
- Ne modifier ni STSPlugin, ni les projets STS.*.
- Un service PARTAGÉ n'hérite pas d'IDisposable : un view model qui le reçoit ne
  doit pas pouvoir le libérer. Seule l'implémentation Dalamud garde IDisposable,
  et c'est le plugin qui la libère. La factory renvoie le type CONCRET
  (MakeGameContext → DalamudGameContext, comme MakeWindowNavigator → WindowNavigator).
  Règle à appliquer à tout service partagé des lots suivants.

LES LOTS
R1 conteneur et services partagés
R2 Export
R3 Lecture
R4 Enregistrement et Participants, avec LibraryStore
R5 Bibliothèque, Réglages, fenêtre principale
R6 nettoyage : accès provisoires, code copié, commentaires ; identifiants
   de scène retirés de ce que voit le joueur et conservés dans le log

### C. R1 : CONTENEUR ET SERVICES PARTAGÉS

Aucune fenêtre n'est modifiée dans ce lot.

1. SceneLog/Di/IPluginFactory.cs et MainDiContainer.cs
   - Make…() pour : repository, recorder, writer, lecture de scène, écriture
     d'export, chaque use case, et les services ci-dessous.
   - Même instance à chaque appel.
   - Les services Dalamud et la Configuration arrivent par le constructeur.
   - Recorder et writer sont créés explicitement au démarrage : le writer
     lance sa boucle d'écriture dans son constructeur.
2. SceneLog/Platform/ : interfaces sans aucun type Dalamud, et leurs
   implémentations Dalamud. Ne PAS nommer ce dossier « Dalamud ».
   - IMainThread : void Post(Action action) (Framework.RunOnTick).
   - ISceneLogLogger : Warning et Error (IPluginLog). Jamais de texte de message.
   - IGameContext : lieu courant, lieu en cache, joueur local, joueurs autour,
     équipe ; événement PlaceChanged déclenché au changement de zone APRÈS la
     mise à jour du cache ; à la connexion cache mis à jour sans événement.
     L'interface n'hérite PAS d'IDisposable (service partagé) ; l'implémentation
     DalamudGameContext garde IDisposable et se désabonne dans Dispose ;
     MakeGameContext renvoie le type concret DalamudGameContext.
3. SceneLog/Services/UiOperations.cs (IUiOperations) : reprend RunCommand,
   _pendingOperations et _lastCommandError — void Run(Func<Task> action,
   Action? onSuccess = null), bool InProgress, string? LastError,
   event Action? Failed (Plugin ouvre la fenêtre principale). À conserver
   exactement : démarrage synchrone sur le fil du jeu, erreur précédente
   effacée au départ, exception synchrone ou asynchrone affichée, onSuccess
   sur le fil du jeu et seulement après un succès. L'identifiant de scène
   d'une SceneRefusedException va dans le log, pas à l'écran.
4. SceneLog/Services/IWindowNavigator.cs et Windows/WindowNavigator.cs :
   ouvrir la lecture, ouvrir l'export, ouvrir ou basculer la fenêtre
   principale, ouvrir les réglages. Créé d'abord, fenêtres données par
   Attach(...).
5. SceneLog/Services/ChatCommandHandler.cs : analyse de /scenelog start,
   pause, resume, stop, config et sans argument. Reçoit ses use cases,
   IUiOperations, IGameContext, IWindowNavigator et SceneSettings. Le
   rechargement de la bibliothèque et le rappel de première scène passent
   par deux événements, SceneStarted et SceneStopped, écoutés par Plugin.
   L'enregistrement auprès d'ICommandManager reste dans Plugin.
6. SceneLog/Services/DtrIndicator.cs : reprend l'entrée de la barre d'infos
   et sa mise à jour, avec la même limite de 2 fois par seconde. Libère
   l'entrée dans Dispose.
7. Plugin.cs : ne fait plus aucun « new » de repository, use case ou service ;
   garde les propriétés utilisées par les fenêtres (elles renvoient vers le
   conteneur ou les services), regroupées sous le commentaire « Accès
   provisoires pour les fenêtres pas encore passées au view model. » ;
   supprime LoadSceneAsync et LoadEntriesPageAsync (inutilisées) ; garde
   l'ordre de Dispose (1) arrêter la capture, 2) retirer l'interface, les
   commandes et les abonnements, 3) mettre en file la scène active,
   4) libérer le writer) ; Dispose ne crée aucune instance.

TESTS R1 — UiOperations avec un faux IMainThread (succès, exception synchrone,
exception asynchrone, InProgress pendant et après, erreur effacée au lancement
suivant, onSuccess non appelé après un échec, identifiant de scène dans le log
pas à l'écran) ; ChatCommandHandler (chaque commande, majuscules, espaces en
trop, titre avec espaces, commande inconnue, événements levés seulement après
un succès) ; les interfaces de Platform n'exposent aucun type Dalamud (test par
réflexion, avec repli sur ReflectionTypeLoadException car Dalamud n'est pas
chargeable dans le contexte de test).

`refactor(scenelog): add di container and shared services`

### D. R2 : Export (fixe le modèle que R3 à R5 suivront)

Comportement identique en jeu. Trois classes selon la durée de vie :

**ExportViewModel** (SceneLog/ViewModels/) — UNE scène, recréé à chaque ouverture :
titre, génération en cours, résultat, erreur de génération, blocs Discord copiés,
apercu Markdown découpé, LatestResult. Constructeur : sceneId, titre,
IPrepareSceneExportUseCase, ExportSession, IMainThread, ISceneLogLogger.
Start() lance la première génération (rien dans le constructeur). Actions :
ChangeFormat, ChangeStyle, SetIncludeHeader, SetIncludeWorld, MarkBlockCopied
(+ NotifyCopied pour le texte complet) — un choix identique ne relance rien.
Lancer une génération efface les messages. État calculé : Title, CanExport,
CanCopyBlock, FirstUncopiedBlock, Message + IsMessageError. Dispose : résultat
ou erreur tardif ignoré, vérification SUR le fil du jeu dans l'action postée.
Apercu Markdown découpé SEULEMENT pour le format Markdown.

**ExportSession** (SceneLog/ViewModels/) — une seule instance, dans le conteneur :
format, style, en-tête, monde (choix conservés d'une scène à l'autre) ;
enregistrement en cours, demande d'écrasement avec chemin ET contenu, message de
succès, erreur d'enregistrement. Constructeur : ISceneExportWriter, IExportFiles,
ISettingsStore, IMainThread, ISceneLogLogger. OnPathChosen(path, content,
extension) : extension ajoutée AVANT le test d'existence, puis écrasement demandé
si le fichier existe (événement OverwriteRequested → la fenêtre se rouvre), sinon
enregistrement. ConfirmOverwrite, CancelOverwrite, StartDirectory (dernier dossier
s'il existe, sinon Documents). Le contenu enregistré est celui du CLIC. Après un
succès : dossier mémorisé + réglages sauvegardés ; après un échec : ni l'un ni
l'autre. Service partagé : pas d'IDisposable.

**ExportWindow** — dessin, dialogue de fichiers, presse-papiers. Constructeur :
IViewModelFactory, ExportSession, FileDialogManager. Plus de Plugin, ni
Plugin.Framework, ni Plugin.Log, ni Task.Run, ni use case. OpenScene : libère
l'ancien view model, en crée un, Start(), ouvre. Fermer la fenêtre ne libère pas
le view model ; Plugin libère la fenêtre (IDisposable, Window n'en a pas dans
cette version de Dalamud) à la fermeture du plugin, avant le writer.
ExportHtmlPreviewView et les calculs de tailles restent dans la vue.

**Platform** (interfaces sans type Dalamud) : IExportFiles (FileExists,
DirectoryExists, DocumentsDirectory) + LocalExportFiles (System.IO) ;
ISettingsStore (Settings, Save()) + DalamudSettingsStore (Configuration +
IDalamudPluginInterface, pas le statique Plugin).

**FACTORY** : IViewModelFactory (SceneLog/Di/) — ExportViewModel
MakeExportViewModel(Guid sceneId, string title), NOUVELLE instance à chaque appel
(pas de ??=). MainDiContainer implémente IPluginFactory ET IViewModelFactory.

**RANGEMENT LIÉ** : PreparedSceneExport perd `Prepared` (utilisé seulement par des
tests ; vérifications par HtmlPreview et Text). Plugin retire PrepareSceneExport,
ExportWriter et FileDialogManager des accès provisoires ; le champ privé du
dialogue reste (Plugin le dessine à chaque image).

**TESTS R2** — ExportViewModel : rien avant Start ; option changée pendant une
génération → seul le dernier résultat ; résultat puis erreur après Dispose ignorés ;
scène supprimée ; exception de génération ; blocs copiés effacés par un nouveau
résultat ; CanExport/CanCopyBlock (génération, enregistrement, écrasement en
attente, aucune ligne visible) ; deux scènes de suite (options conservées, blocs
copiés non) ; aperçu Markdown découpé seulement en Markdown ; génération efface
les messages ; copie → message. ExportSession : fichier absent/existant,
confirmation, annulation, extension avant test d'existence, contenu du clic
conservé, succès (dossier + sauvegarde) / échec (ni l'un ni l'autre), dossier de
départ disparu → Documents. Architecture : réflexion — aucun constructeur, champ
ou membre public de SceneLog.ViewModels n'utilise un type Dalamud; MakeExportViewModel
renvoie deux instances différentes (conteneur construit avec un proxy DispatchProxy
pour IDalamudPluginInterface, autres services null — référence Dalamud.dll ajoutée au
projet de tests via $(AppData), même mécanisme que Dalamud.NET.Sdk).

`refactor(scenelog): add export view model`

**NOTE POUR R6 (ne pas faire maintenant)** — Les view models utilisent des classes
pures rangées dans SceneLog.Windows (ExportWindowModel, MainWindowModel). Les
déplacer pour qu'un view model ne dépende plus du dossier des fenêtres, avec un
test d'architecture (étendre la réflexion : aucun type de SceneLog.ViewModels ne
référence SceneLog.Windows).

### E. R3.1 : view model de la lecture

Même modèle que l'export. Comportement identique en jeu, sauf la conservation du
brouillon d'alias décrite plus bas. R3.2 découpera ensuite les vues ; il ne fait pas
partie de R3.1.

NE PAS MODIFIER : SceneViewCoordinator, SceneSnapshotReader,
UpdateSceneReadingUseCase, SceneReading, SceneReadingModifiers et SceneRowText.
On déplace leur utilisation, pas leur logique.

**SceneViewModel** (SceneLog/ViewModels/) — une NOUVELLE instance par scène via
IViewModelFactory.MakeSceneViewModel(Guid sceneId, string title). Aucune session :
rien ne survit d'une scène à l'autre. Constructeur : sceneId, titre, ISceneReader,
IUpdateSceneReadingUseCase, IActiveScene, IWindowNavigator, IMainThread,
ISceneLogLogger, TimeProvider. IActiveScene est une nouvelle interface du Domain,
avec la seule propriété ActiveSceneId, implémentée par SceneRecorder.

Le view model contient son SceneViewCoordinator et reprend StartLoad,
TryApplyLoadError, StartRecalc et RunModification, ainsi que le filtre et son cache,
le remplaceur d'alias, les canaux présents et les brouillons d'alias. État exposé :
Title et Subtitle (alias appliqués), IsCurrentScene, Scene, VisibleRows, RowsVersion,
HiddenCount, PresentChannels, IgnoredLines, LoadError, ModificationError, IsLoading
(chargement OU recalcul), IsBusy, SearchQuery, ShowHidden, ScrollToBottomRequested.
Actions : Start, Update, HideLines, ShowLines, ResetLines, SetPersonVisible,
SetChannelVisible, SetKeepRolls, SetCleanSimpleParentheses, SaveAlias, OpenExport,
FormatRow, AcknowledgeScroll, Dispose. Start lance le premier chargement ; rien ne
démarre dans le constructeur. Update est appelé à chaque image : fin de scène,
rafraîchissement final, rafraîchissement d'une seconde au plus, avec l'heure fournie
par TimeProvider. Dispose ignore toute action postée ensuite ; une modification déjà
lancée va quand même jusqu'au disque.

**SceneWindow** — constructeur : IViewModelFactory seulement. Plus de Plugin,
Plugin.Framework, Plugin.Log, Task.Run ni use case. OpenScene libère l'ancien view
model, en crée un, le démarre et ouvre la fenêtre. L'état purement graphique
(panneau, menu, popup de renommage, cache des hauteurs, première descente en bas)
est regroupé dans UNE classe privée recréée à chaque OpenScene. La première descente
est initialisée avec IsCurrentScene. Le menu garde les Ids et le locuteur du clic.
Fermer la fenêtre ne libère pas le view model ; la fenêtre est IDisposable et Plugin
la libère avant le writer.

**SUIVI DU BAS INCHANGÉ** — le chargement mémorise la demande, le recalcul APPLIQUÉ
lève ScrollToBottomRequested, la vue décide (joueur déjà en bas ou première
ouverture) puis appelle AcknowledgeScroll. La demande n'est consommée que si des
lignes ont été dessinées.

**SEUL CHANGEMENT VOULU : brouillon d'alias** — dans le panneau, le brouillon n'est
plus supprimé avant l'enregistrement : il est conservé jusqu'au succès, y compris en
cas d'échec. Échap restaure toujours l'alias enregistré. Une valeur inchangée
supprime le brouillon sans rien lancer.

**PLUGIN** — SceneReader et UpdateSceneReading sont retirés des accès provisoires.
OpenSceneReader et OpenSceneExport restent, MainWindow s'en sert encore.

**TESTS R3.1** — faux lecteur et faux use case contrôlables, FakeMainThread et
FakeTimeProvider : rien avant Start ; chargement/recalcul puis lignes visibles et
IsLoading jusqu'à la fin du recalcul ; scène en cours (pas de rafraîchissement avant
une seconde, un seul à la fois, aucun pour une scène terminée) ; fin de scène pendant
un chargement ; ScrollToBottomRequested levé par le recalcul seulement, jamais par une
modification, gardé tant qu'il n'est pas acquitté ; modification pendant un
chargement sans perte ; succès/échec de modification et erreurs séparées ; brouillon
d'alias conservé après échec, retiré après succès, valeur identique sans lancement ;
filtre sur le texte affiché alias compris et lignes masquées ; scène supprimée ;
exceptions de lecture et de recalcul ; arrivées après Dispose ignorées avec
modification tout de même exécutée ; deux scènes sans fuite de recherche ou de
brouillons ; architecture étendue à SceneViewModel ; deux instances différentes par
la factory.

`refactor(scenelog): add scene view model`

### F. R4 : Enregistrement et Participants, avec LibraryStore

Relire les parties A et B. Comportement identique en jeu : on déplace, on
n'améliore pas. Un défaut trouvé en route va dans le rapport.

1. DOMAIN
   - IRecordingStatus, qui hérite d'IActiveScene, en lecture seule : State,
     CurrentScene, BufferedCount, RecentBufferSpeakers,
     OutOfSelectionSpeakers. Implémentée par SceneRecorder, sans changer sa
     logique.
   - IListScenesUseCase : renvoie SceneLibrary depuis le repository.

2. SceneLog/ViewModels/LibraryStore.cs : une instance partagée
   Constructeur : IListScenesUseCase, IListInterruptedScenesUseCase,
   IMainThread.
   - Scenes, Unreadable, Interrupted, IsLoading, Error, Reload().
   - Reprend RequestLoad tel quel : numéro de version, résultat périmé jeté,
     erreur mémorisée, pas de nouvel essai automatique.
   - Pas d'IDisposable : service partagé.

3. ParticipantsViewModel : une instance
   Constructeur : IRecordingStatus, IUpdateSceneSelectionUseCase,
   IUiOperations, IGameContext.
   - Gère les deux contextes : choix en attente avant le démarrage, scène
     active ensuite. La vue ne choisit pas entre les deux, elle lit Mode,
     Participants et IsDuringScene.
   - EnrolledRows, Candidates, Source, Query, IsBusy ; SetMode, Add, Remove,
     SelectSource, RefreshCandidates, ResetPending.
   - Autour et Équipe : lus AU CLIC seulement, jamais dans Update().
   - Pendant une scène, Add passe en mode « choisis » et le joueur local est
     transmis au use case, comme aujourd'hui.
   - Personne déjà présente : comparaison par Speaker.Matches.

4. RecordingViewModel : une instance, IDisposable
   Constructeur : IStartSceneUseCase, IResumeInterruptedSceneUseCase,
   IFinishInterruptedSceneUseCase, IRecordingStatus, LibraryStore,
   ParticipantsViewModel, IUiOperations, IGameContext, ISettingsStore,
   IWindowNavigator.
   - Title, Place, IncludeRecent, BufferedCount, BufferMinutes,
     IsRecording, IsBusy, Interrupted, CanResumeInterrupted, LastScene.
   - Start, ResumeInterrupted, FinishInterrupted, OpenReader, OpenExport,
     OnOpened.
   - Lieu : prérempli à l'ouverture et au changement de zone, sauf si le
     joueur a saisi le sien. Le view model s'abonne lui-même à PlaceChanged
     et se désabonne dans Dispose.
   - Au démarrage, copier titre, lieu, mode et participants AVANT de lancer
     l'opération.
   - Après un SUCCÈS seulement : vider le titre, repréremplir le lieu, appeler
     ResetPending, puis lever l'événement SceneStarted, écouté par Plugin
     comme celui de ChatCommandHandler. Après un échec, la saisie reste.
   - Tampon vide : IncludeRecent repasse à faux.

5. UNE SEULE COPIE DE LA SCÈNE PAR IMAGE
   CurrentScene fait une copie complète à chaque lecture. Chaque view model
   a donc une méthode Update(), appelée une fois par image avant le dessin,
   qui lit CurrentScene et ActiveSceneId une fois et les garde. Les propriétés
   lisent cette copie, jamais l'enregistreur directement. Le joueur local est
   lu au même endroit. Précision validée : « une seule copie » s'entend par
   view model et par image. RecordingViewModel expose aussi CurrentScene,
   ActiveSceneId et State mis en cache pour le bandeau.

6. VUES, internal sealed, dans SceneLog/Windows
   - RecordingView(RecordingViewModel, ParticipantsView) : formulaire, scènes
     interrompues, bouton Démarrer, dernière scène, calcul de la place
     réservée en bas.
   - ParticipantsView(ParticipantsViewModel) : boutons radio, deux colonnes,
     lignes de personnes.
   - VSpace, HSeparator et DisabledButton servent aussi aux autres onglets :
     les DÉPLACER dans UiTheme, sans les dupliquer.
   - Mêmes identifiants ImGui, mêmes BeginChild, même ordre de dessin.

7. MAINWINDOW ET PLUGIN
   - MainWindow reçoit Plugin (provisoire, jusqu'à R5), RecordingViewModel,
     ParticipantsViewModel et LibraryStore, et crée les deux vues.
     Bibliothèque lit LibraryStore à la place des anciens champs ; bandeau lit
     le snapshot CurrentScene, ActiveSceneId et State de RecordingViewModel.
   - Retirer de Plugin : StartScene, ListInterruptedScenes,
     ResumeInterruptedScene, FinishInterruptedScene, UpdateSceneSelection,
     GamePlace, GetCurrentPlace, GetLocalPlayerSpeaker, GetNearbyPlayers,
     GetPartyMembers, LoadLibraryAsync, OnPlaceChanged. NotifySceneStarted
     devient privée.
   - Plugin libère RecordingViewModel avant le contexte du jeu.
   - Les view models à instance unique sont créés par IPluginFactory.
     IViewModelFactory reste réservée à ceux créés à chaque scène.

TESTS R4
LibraryStore :
- chargement ; deux appels rapprochés, seul le dernier compte ; erreur, puis
  succès qui l'efface
RecordingViewModel :
- lieu prérempli, changement de zone, lieu saisi conservé
- démarrage réussi : saisie vidée, événement levé ; échec : saisie gardée,
  pas d'événement
- rattrapage transmis, puis remis à faux quand le tampon est vide
- valeurs transmises = celles du clic, même si la saisie change ensuite
- reprise d'une scène interrompue impossible si une scène est active
- après Dispose, un changement de zone ne fait plus rien
ParticipantsViewModel :
- avant une scène : ajouter, retirer, doublon refusé, use case jamais appelé
- pendant une scène : use case appelé avec le bon mode, la bonne liste et le
  joueur local
- trois sources, recherche sans accents, personnes déjà choisies absentes
- Autour et Équipe : aucune lecture sans clic
- sélection vidée après un démarrage, conservée après un échec
- Update() ne lit CurrentScene qu'une fois
Architecture : test étendu aux nouveaux view models et à LibraryStore.

Commit prévu : `refactor(scenelog): add recording and participants view models`

RAPPORT : fichiers, lignes de MainWindow.cs et Plugin.cs avant et après, accès
provisoires restants, défauts repérés, total des tests. S'arrêter là. Ne pas
commencer R5.

### G. R5 : Bibliothèque, Réglages et fenêtre principale

Comportement identique en jeu, on déplace sans améliorer. Un défaut trouvé en
route va dans le rapport. Mêmes identifiants ImGui, même ordre de dessin.

0. D'ABORD, deux tests oubliés en R4, dans ParticipantsViewModelTests :
   pendant une scène, Remove et SetMode appellent le use case avec le bon
   mode, la bonne liste et le joueur local.

1. DOMAIN
   - IRecordingStatus : ajouter PendingSceneIds, les scènes qui ont des
     entrées en attente d'écriture. Lu sous le verrou, sans copier les
     entrées.
   - IWriteStatus : une seule propriété, LastError. ISceneWriteQueue en
     hérite.
   - ISetBufferMinutesUseCase : applique SceneRecorder.SetBufferMinutes, avec
     les mêmes bornes et la même exception.

2. LibraryViewModel : une instance
   Constructeur : LibraryStore, IRenameSceneUseCase, IDeleteSceneUseCase,
   IRecordingStatus, IUiOperations, IWindowNavigator, TimeProvider.
   - SearchQuery, DatePreset, VisibleScenes avec le cache actuel (liste,
     recherche, période, jour), Unreadable, IsLoading, IsBusy.
   - IsActive(id), BlockedReason(id) : occupé, scène active, entrées en
     attente, dans cet ordre.
   - Reload, Rename, Delete, OpenReader, OpenExport. Rename et Delete
     rechargent après un succès seulement.
   - Update() lit ActiveSceneId et PendingSceneIds une fois par image, et
     seulement quand l'onglet Bibliothèque est affiché, comme aujourd'hui.

3. SettingsViewModel : une instance
   Constructeur : ISettingsStore, ISetBufferMinutesUseCase.
   - IsChannelEnabled, SetChannelEnabled : nouvelle liste créée puis
     remplacée, jamais modifiée en place, car la capture la lit aussi.
   - BufferMinutes, SetBufferMinutes : borné de 0 à 60, appliqué PUIS
     sauvegardé.
   - KeepRolls, CleanSimpleParentheses et leurs setters.
   - Chaque changement sauvegarde les réglages une fois.

4. MainViewModel : une instance
   Constructeur : IPauseSceneUseCase, IResumeSceneUseCase, IStopSceneUseCase,
   RecordingViewModel, LibraryStore, IUiOperations, IWriteStatus,
   ISettingsStore, IWindowNavigator, TimeProvider, string? startupWarning.
   - Tab, SelectTab : ouvrir Bibliothèque recharge la liste.
   - Errors : commande, écriture, démarrage, bibliothèque, dans cet ordre.
   - Bandeau : HasBanner, BannerText, IsPaused, IsBusy, Pause, Resume, Stop,
     OpenReader, OpenExport. Il lit la copie déjà prise par
     RecordingViewModel, pas l'enregistreur. Stop recharge la bibliothèque
     après un succès.
   - Rappel : IsReminderVisible, ShowReminderIfNeeded() qui renvoie vrai s'il
     s'affiche, DismissReminder() qui note le rappel comme vu et sauvegarde.

5. VUES, internal sealed, dans SceneLog/Windows
   - LibraryView : recherche, tableau, menu « … », dossiers illisibles. Les
     popups Renommer et Supprimer sont dessinées par DrawPopups(), appelée par
     la fenêtre APRÈS l'onglet, quel que soit l'onglet affiché. OpenPopup et
     BeginPopupModal restent au niveau de la fenêtre.
   - SettingsView : la valeur du curseur en cours de réglage reste dans la
     vue.
   - BannerView : le bandeau.

6. MAINWINDOW
   - Reçoit MainViewModel, RecordingViewModel, ParticipantsViewModel,
     LibraryViewModel et SettingsViewModel. Plus de Plugin ni de LibraryStore.
   - Garde : marges et thème, erreurs, rappel, onglets, assemblage des vues,
     appel des Update().

7. PLUGIN
   - Supprimer tous les accès provisoires, SetBufferMinutes, et rendre
     Configuration privée.
   - L'avertissement sur les canaux inconnus reste calculé par Plugin et
     passe au conteneur, comme la Configuration.
   - Après un démarrage : recharger LibraryStore si la fenêtre est ouverte,
     puis ouvrir la fenêtre si ShowReminderIfNeeded() renvoie vrai.
   - Configuration.Save() disparaît : ISettingsStore est le seul chemin de
     sauvegarde.
   - Les propriétés [PluginService] deviennent privées.

TESTS R5
- LibraryViewModel : filtre et cache, changement de jour, les trois motifs de
  blocage et leur ordre, renommer et supprimer avec succès puis échec
- SettingsViewModel : canal activé et désactivé sans modifier l'ancienne
  liste, durée bornée, une sauvegarde par changement, aucune sauvegarde si
  l'application échoue
- MainViewModel : ordre des erreurs, onglet Bibliothèque recharge, bandeau en
  cours, en pause et absent, Stop réussi et en échec, rappel affiché puis noté
  comme vu à la fermeture seulement
- PendingSceneIds : avant et après AcknowledgePending
- Architecture : test étendu aux nouveaux view models ; aucune classe de
  SceneLog hors Plugin n'a de champ ou de paramètre de type Plugin

Commit prévu : `refactor(scenelog): remove plugin dependency from main window`

RAPPORT : fichiers, lignes de MainWindow.cs et Plugin.cs avant et après, ce
que Plugin expose encore, défauts repérés, total des tests. Ne pas commencer
R6.

### Lot 9 — Publication séparée de SceneLog

- Les versions de `SceneLog/SceneLog.csproj` et `SceneLog.Domain/SceneLog.Domain.csproj` sont identiques, sous la forme `X.Y.Z.0`. `v25.5.0` publie STSPlugin, l'API et le site ; `scenelog-1.0.0` publie SceneLog seul.
- `.github/workflows/build.yml` est limité aux tags `v*`. `deploy.yml` n'est pas modifié.
- `.github/workflows/scenelog.yml` se déclenche sur `scenelog-*` et `workflow_dispatch`, sous Windows avec les mêmes actions et l'étape Dalamud que `build.yml`. Il teste SceneLog en Release, construit en `x64`, vérifie dans `SceneLog/bin/x64/Release/SceneLog/latest.zip` la présence à la racine de `SceneLog.dll`, `SceneLog.Domain.dll` et `SceneLog.json`, puis copie le paquet en `scenelog.zip`.
- Sur un tag, le workflow exige exactement `scenelog-X.Y.Z` et une `AssemblyVersion` `X.Y.Z.0` dans le manifeste produit, avec un message donnant les deux valeurs en cas d'écart. La release utilise `softprops/action-gh-release@v2`, `files: scenelog.zip`, `name: SceneLog X.Y.Z` et **`make_latest: false`**, commenté pour préserver le `releases/latest` de STSPlugin. Sans tag, `actions/upload-artifact@v4` publie l'artifact d'essai sans release.
- `tools/Update-SceneLogRepo.ps1`, compatible Windows PowerShell 5.1, est lancé manuellement après la release. Il lit la version et `Name`, `Author`, `Description`, `Tags`, `Punchline` dans `SceneLog/SceneLog.json`, construit le lien `releases/download/scenelog-X.Y.Z/scenelog.zip` et vérifie sa présence en ligne avant toute écriture (`-SkipOnlineCheck` pour les essais). `-RepoFile` vaut `repo.json` par défaut.
- Dans `repo.json`, l'entrée est recherchée par `InternalName = SceneLog`, créée ou mise à jour **après STSPlugin**, sans changer les valeurs de STSPlugin. Elle reprend les champs de STSPlugin, ajoute `Tags` et `Punchline`, exclut `IconUrl` et utilise le lien versionné pour `DownloadLinkInstall` et `DownloadLinkUpdate`. Écriture UTF-8 sans BOM, accents préservés. Les essais se font sur une copie dans `SceneLog.Tests/bin` : création, mise à jour, second lancement sans changement et refus hors ligne ; la commande `UpdateRepoJson` est également vérifiée sur copie pour conserver SceneLog. **Le vrai `repo.json` n'est pas modifié pendant ce lot.**
- README documente l'installation dans le même dépôt, les commandes `/scenelog`, `%AppData%\XIVLauncher\pluginConfigs\SceneLog`, la confidentialité 100 % locale et les quatre étapes de publication. CLAUDE documente les deux familles de tags et le rôle du script. Les tests sensibles à la langue ou à l'heure locale sont vérifiés et corrigés dans les tests si nécessaire, jamais en changeant le plugin pour la CI.

---

## 10. Revue par Claude

À fournir pour chaque lot : la branche poussée (le dépôt est public) et le rapport de Mistral.

Claude vérifie le code face au plan, pas seulement face au rapport :

- [ ] Principes du § 1 : aucun réseau, brut immuable, rien écrit sans action
- [ ] `IChatMessage` jamais conservé, abonnements retirés au `Dispose`
- [ ] Aucune I/O ni attente dans `Draw()` ou le handler de chat
- [ ] Aucun texte de joueur dans les logs (hors sonde du lot 0)
- [ ] Aucune perte ni doublon en cas d'échec ou de crash
- [ ] Les tests éprouvent le vrai code et échoueraient si la règle était cassée
- [ ] Aucun fichier modifié hors périmètre

Verdict : **accepté**, **accepté avec retouches** ou **à reprendre**, avec une liste de corrections à transmettre à Mistral. Un lot n'ouvre le suivant qu'une fois accepté.

### Recette finale, en jeu

1. Une vraie scène d'une heure ou plus, à plusieurs, avec HRP et messages coupés.
2. Oublier de lancer, puis récupérer les dernières minutes.
3. Fermer brutalement le jeu, relancer, reprendre la scène.
4. Exporter dans les trois formats, puis relire le texte en entier.
5. Installer STSPlugin et SceneLog depuis le dépôt, ensemble et séparément.
