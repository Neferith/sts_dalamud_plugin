# CLAUDE.md — Système Très Simple (STS)

Bienvenue dans le projet STS. Ce fichier documente l'architecture, les conventions et les pièges connus pour que tu puisses travailler efficacement sans régressions.

---

## Vue d'ensemble

STS est un écosystème full-stack autour d'un système de roleplay tabulaire Final Fantasy XIV pour la guilde **Nouvelle Lune**. Il comprend un plugin Dalamud, une API backend, deux frontends Blazor et une intégration Discord.

**Stack tech :** C# / .NET 10 partout. Dalamud + ImGui pour le plugin, ASP.NET Core Minimal API, Blazor WASM, xUnit + FluentAssertions, Docker + Nginx sur OVH VPS, Discord.Net.

---

## Structure de la solution

```
STS.sln
├── STS.Domain/              # Modèles partagés, DataSource/DataModel, repositories partagés ; namespace : Sts.Domain
├── STS.Domain.Dice/         # Moteur de dés et use cases de dés ; namespace : Sts.Domain.Dice
├── STS.Domain.Content/      # Contenu modifiable (règles, QuickLinks, SiteSettings, données de référence) ; partagé API ↔ Web ↔ Admin
├── STS.Domain.Character/    # Modèle Character, ICharacterRepository, use cases character ; namespace : Sts.Domain.Character
├── STS.Domain.User/         # Modèle User (roles : Admin/Member), IUserRepository, use cases auth ; namespace : Sts.Domain.User
├── STS.Domain.Tests/        # Tests xUnit de STS.Domain et STS.Domain.Dice
├── STS.Api.Tests/           # Tests xUnit de l'infrastructure API
├── STSPlugin.Tests/         # Tests xUnit du plugin (logique pure, sans Dalamud)
├── STS.Infrastructure/      # EF Core et SQLite : règles du site et données de référence, migrations
├── STS.Export/              # Exports d'une fiche : PDF, fiche MJ, fiche de job, Discord
├── STS.Api/                 # ASP.NET Core Minimal API ; JWT auth ; endpoints CRUD ; déploiement Docker
├── STS.Admin/               # Blazor WASM ; interface d'administration (CRUD, filtres, tri, gestion utilisateurs)
├── STS.Web/                 # Blazor WASM ; frontend public ; fiches personnages ; auth membre
├── STS.Discord/             # BackgroundService Discord.Net ; pattern décorateur sur les use cases
├── STSPlugin/               # Plugin Dalamud ; référence STS.Domain + STS.Domain.Dice + STS.Domain.Character
├── SceneLog.Domain/         # Domaine SceneLog : capture, lecture, nettoyage et exports
├── SceneLog/                # Plugin Dalamud SceneLog : conteneur, view models, vues et services
└── SceneLog.Tests/          # Tests xUnit de SceneLog et de son domaine
```

---

## Architecture — règles strictes

Le projet applique la **Clean Architecture**. Ne jamais la violer.

| Couche | Projets | Ce qu'elle contient |
|---|---|---|
| Domain | `STS.Domain`, `STS.Domain.Dice`, `STS.Domain.Content`, `STS.Domain.Character`, `STS.Domain.User` | Interfaces, use cases, modèles métier |
| Infrastructure | `STS.Infrastructure`, `STS.Api` | Implémentations concrètes (SQLite, fichiers JSON, HTTP) |
| Presentation | `STS.Admin`, `STS.Web`, `STSPlugin` | UI uniquement |
| Cross-cutting | `STS.Discord` | Décorateurs autour des use cases |

**Règle d'or :** Les interfaces et implémentations de use cases restent dans le domain. Les implémentations d'infrastructure restent dans `STS.Infrastructure` (SQLite) ou `STS.Api` (fichiers JSON). **Un use case = une opération.**

### Dépendances entre projets domain

```
STS.Domain.Dice       →  STS.Domain
STS.Domain.Character  →  STS.Domain + STS.Domain.User   (RankKey, Rank, RollAction… + UserRole, CharacterLimits)
STS.Domain.User       →  (aucune)          User est autonome
STS.Domain.Content    →  STS.Domain        (modèles des données de référence)
STS.Infrastructure    →  STS.Domain.Content + STS.Domain.Character
STS.Export            →  STS.Domain + STS.Domain.Content + STS.Domain.Character
STS.Api               →  STS.Infrastructure + STS.Export + STS.Discord + tous les projets domain, sauf STS.Domain.Dice
STSPlugin             →  STS.Domain + STS.Domain.Dice + STS.Domain.Character
STS.Web               →  STS.Domain.Character + STS.Domain.User
```

`STS.Domain.Dice` dépend de `STS.Domain`, jamais l'inverse. Seuls `STSPlugin` et `STS.Domain.Tests` référencent `STS.Domain.Dice`.

`Character.UserId` est un `Guid?` nu — pas de référence directe à la classe `User` dans le modèle,
mais `STS.Domain.Character` référence `STS.Domain.User` pour `UserRole` et `CharacterLimits`.
Pas de dépendance circulaire (`STS.Domain.User` ne dépend de rien).

---

## SceneLog — architecture et pièges

`SceneLog.Domain` porte les règles et les use cases, `SceneLog` le plugin Dalamud et `SceneLog.Tests` les tests. Dans le plugin, chaque classe a un seul rôle :

- **Conteneur** (`MainDiContainer`) : seul endroit qui instancie les services et view models, sans logique.
- **View model** : état et actions d'une vue, avec ses use cases en constructeur, sans type ImGui ou Dalamud.
- **Vue** : dessin de l'état et appel des actions ; uniquement l'état graphique (popup, défilement, caches), pas de use case ni de `Task.Run`.
- **Plugin** : point d'entrée Dalamud, création du conteneur et des fenêtres, abonnements et libération ; il n'expose aucun use case.

Les dépendances vont de la vue vers le view model, puis vers les use cases et interfaces du Domain, jamais l'inverse. Ne passer ni `Plugin` ni `IPluginFactory` à une vue, un view model ou un service. L'état d'un view model change sur le fil du jeu ; le travail en arrière-plan revient par `IMainThread`. L'injection est manuelle (`Make…()`, singletons avec `??=`, nouvelle instance par scène si nécessaire). Un service partagé n'est pas `IDisposable` ; son implémentation Dalamud est libérée par le Plugin.

Les view models de la fenêtre principale sont créés au démarrage. Lecture et Export en créent un nouveau à chaque scène ouverte et libèrent l'ancien, qui ignore alors les résultats tardifs.

Pièges ImGui propres à SceneLog :

- `Window` applique déjà `GlobalScale` à `Size` et `SizeConstraints` ; ne l'appliquer que aux dimensions utilisées dans `Draw()`. Les marges de fenêtre se poussent dans `PreDraw` et se retirent dans `PostDraw`.
- Une popup s'ouvre au même niveau d'identifiants que son `BeginPopup`. Depuis un menu, poser un drapeau puis l'ouvrir après `EndPopup`. Garder les `Push`/`Pop` conditionnels dans une variable locale.
- Utiliser `TextUnformatted` pour les textes des joueurs et `AllowWhenDisabled` pour leurs infobulles. Pas de `BeginTabBar` ni d'emoji : boutons manuels et icônes FontAwesome.
- Pousser `WindowBg` dans `Draw()` n'a pas d'effet : le fond est déjà dessiné.

---

## Publication

- **`verify.yml`** : à chaque push, teste toute la solution, prépare le zip de STSPlugin et contrôle son contenu. `tools/Test-Release.ps1` fait les contrôles et peut se lancer à la main avant un tag.
- **Tags `v*`, par exemple `v25.5.0`** : publient STSPlugin (`build.yml`), l'API et le site (`deploy.yml`), seulement si `verify.yml` réussit. Le tag, `Directory.Build.props` et `repo.json` doivent porter la même version. Fusionner sur `master` **après** la release : `repo.json` y annonce la version aux joueurs.
- **Tags `scenelog-*`, par exemple `scenelog-1.0.0`** : publient SceneLog seul via `.github/workflows/scenelog.yml`. Le workflow accepte aussi un essai manuel sans release. La version des deux projets SceneLog est identique et son quatrième chiffre est toujours `0` ; le tag `scenelog-X.Y.Z` doit correspondre à l'`AssemblyVersion` `X.Y.Z.0` du manifeste produit. `make_latest: false` est obligatoire pour ne pas déplacer la release `latest` utilisée par STSPlugin.
- **`tools/Update-SceneLogRepo.ps1`** : script manuel compatible Windows PowerShell 5.1, à lancer après la release. Il lit la version et les métadonnées SceneLog, vérifie le zip en ligne (sauf `-SkipOnlineCheck`), puis crée ou met à jour l'entrée SceneLog **après STSPlugin** dans `repo.json`, sans changer les valeurs de STSPlugin. `-RepoFile` permet de travailler sur une copie ; l'écriture est en UTF-8 sans BOM.

Depuis la racine du dépôt, la commande complète est :

```powershell
powershell -ExecutionPolicy Bypass -File tools\Update-SceneLogRepo.ps1
```

---

## Namespaces

- `STS.Domain` → **`Sts.Domain`**
- `STS.Domain.Dice`, use cases de dés compris → **`Sts.Domain.Dice`** (namespace unique)
- `STS.Domain.Content` → **`Sts.Domain.Content`**
- `STS.Domain.Character` → **`Sts.Domain.Character`**
- `STS.Domain.User` → **`Sts.Domain.User`**
- `STS.Domain` repositories partagés → **`Sts.Domain.Repository`**
- `STS.Domain` datasource → **`Sts.Domain.DataSource`**
- `STS.Admin` → `Sts.Admin` (racine) et `STS.Admin` (sous-dossiers — incohérence héritée, ne pas changer)
- Use cases plugin → **`STSPlugin.CharacterUseCases`**
- Use cases auth plugin → **`STSPlugin.UseCases.Auth`**
- État auth plugin → **`STSPlugin.Auth`**

---

## Conventions de nommage

- Use cases : `ICreateCharacterUseCase`, `IAuthenticateUserUseCase` (un verbe, une opération)
- Repositories : `ICharacterRepository`, `IUserRepository`. Ceux des données de référence n'ont pas de `I` (`TraitRepository`, `DefaultTraitRepository`) : incohérence héritée, ne pas changer
- Fakes de test : `FakeRulesDataSource`, `FakeRulesRepository` (**pas de framework de mock**)
- DTOs API : `UserDto`, `CreateUserRequest`, `LoginRequest` — dans la couche API, pas dans le domain

---

## Règles xmldoc — obligatoires sur tous les membres publics

```csharp
/// <summary>Authentifie un utilisateur par son nom et son code d'accès.</summary>
/// <param name="username">Nom d'utilisateur saisi.</param>
/// <param name="plainCode">Code d'accès en clair (non haché).</param>
/// <returns>L'utilisateur authentifié, ou null si les identifiants sont incorrects.</returns>
public async Task<User?> ExecuteAsync(string username, string plainCode) { ... }
```

Utiliser `<inheritdoc/>` sur les implémentations d'interface.

---

## Patterns établis

### DataSource partagée (IDataSource)

`IDataSource` est dans `Sts.Domain.DataSource`. Deux méthodes :
- `Load()` — sync, retourne depuis le cache mémoire
- `LoadAsync()` — async, charge la source et remplit le cache

**Implémentations :**
- `LocalJsonDataSource` — lit un fichier de règles sur disque (plugin : `reference.json`, livré avec lui)
- `RemoteJsonDataSource` — GET HTTP sync avec timeout (plugin mode remote)
- `CachedDataSource` — décorateur `/api/v2/data` → `reference_cache.json` → fichier livré (plugin)
- `SqliteReferenceDataSource` — base SQLite (API et exports)
- `HttpDataSource` — GET `/api/v2/data` async avec cache mémoire (STS.Web)

**Dans STS.Web** : `HttpDataSource.LoadAsync()` est appelé au démarrage avant `host.RunAsync()`. Les repositories singletons appellent `Load()` de façon synchrone ensuite.

### Repositories de données de référence

Les interfaces `TraitRepository`, `JobRepository`, `AbilityRepository` et `ActionRepository` sont dans `Sts.Domain.Repository`. Les implémentations `Default*Repository` sont aussi dans `STS.Domain` — elles prennent `IDataSource` et sont partagées entre plugin et web.

**Constructeur pré-charge :** les Default*Repository chargent dans leur constructeur via `dataSource.Load()`. C'est possible car `Load()` est synchrone et le cache est déjà rempli (pre-load async au démarrage côté web, sync côté plugin).

### Actions structurées et conditions d'effets

Les **types d'action** (« Attaque ») et leurs **caractéristiques** (« Type d'attaque » : Mêlée, À distance, Magique) sont des données, déclarées dans l'admin : pas d'enum, et aucun identifiant de type dans le code. Seule exception, `LegacyContexts`, qui traduit les contextes texte de la 25.5.

- `ActionCatalog` : types et caractéristiques déclarés. `FindProblem` contrôle un jet ou une condition, `Complete` ajoute les valeurs par défaut.
- `ActionDetails` : ce qu'est un jet, un type et une valeur par caractéristique.
- Un effet de trait choisit ses jets par `When` et `Unless` (`ActionCondition`). Passer par `TraitEffect.AppliesTo(action)`, jamais par une comparaison de contextes.
- **Une valeur absente est demandée au joueur.** `ActionCatalog.PossibleRolls` donne les jets possibles ; à partir de deux, `RollChoice` prépare la question et `RollChoicePopup` la pose. Une caractéristique qui a une valeur par défaut n'est pas demandée : elle s'affiche au-dessus, déjà choisie (`RollSetting`). Un bouton d'action passe toujours par `Plugin.RequestRoll`, jamais directement par `StartRoll`.
- **En `/random`, tous les dés viennent du jeu.** Avantage ou désavantage : le mode est décidé au lancement, et le second `/random` part une seconde après la réception du premier, puis est renvoyé chaque seconde jusqu'à la réponse : le jeu ignore sans rien dire un `/random` trop rapproché (`Engine.PendingFirstSet`, `Plugin.SecondRandomDelay`). Un reroll n'en lance qu'un, comparé au set écarté, ou deux si le jet n'en avait pas.
- **Le milieu se choisit au début de l'event** : caractéristique marquée `PerEvent`, posée dans « Nouvel event… ». `EventConditions.Apply` retire des traits ce qui ne vaut pas pour cet event ; le moteur et les vues ne voient que le résultat (`Plugin.EquippedTraits`).
- **Un reroll lié à une action** (effet `Rerolls` avec condition) est compté à part (`RerollRules.ForAction`, `StsEngine.ActionRerolls`) et dépensé avant ceux de l'event.
- **Passifs d'une fiche** : `Character.GetPassiveTraitIds()` pour les calculs (trait d'origine choisi et traits certifiés), jamais `OriginTraitId` seul. Pour l'affichage, `CharacterKnowledge` : `GetPassives`, `GetKnowledge` et `GetOtherCertifications`.
- **Une connaissance est un trait de catégorie « Connaissance »**, un par sujet, donné par une certification et jamais équipé (`Trait.NeedsCertification`). Le sous-sujet est dans le nom de la certification : « Histoire (Eorzea) ». Toute saisie de certification passe par `CertificationDraft`.
- **Points, niveaux et armes : toujours `CharacterSkills.For(character, jobs)`** (points dépensés, coût, refus, maîtrise), dans le plugin, le site, l'admin et les exports. L'arme principale du job est offerte et maîtrisée sans être apprise. Rien en main : le personnage se bat à mains nues (`mains_nues`). La case « Entraînement » (`Plugin.IsTraining`) enlève le palier 8.
- **Une posture est un trait qui se déclare** (`Trait.Activation`, avec le libellé de son interrupteur) : sans effet tant que le joueur ne l'active pas, sauf ses effets `WhenInactive`. `Stances.Apply` passe avant `EventConditions.Apply` ; le moteur et les vues ne voient que le résultat (`Plugin.EquippedTraits`).
- **`CombatSession`** garde les postures actives et les utilisations comptées, pour le personnage joué et sans rien enregistrer. « Nouveau combat » coupe les postures et rend les limites par combat ; « Nouvel event… » et un autre personnage remettent tout. Une synchronisation ne coupe rien.
- **Limite d'une compétence : `Ability.LimitAt(niveau)`**, jamais `UsageLimit` seul : un niveau peut la changer. Texte et nombre dans `UsageLimit`.
- **`LegacyKnowledge` convertit les fiches de la 25.5** : commande `convert-characters [--check]` pour celles du site, au chargement pour celles du PC. Format figé, ne rien y ajouter.
- **Une action personnalisée est enregistrée aux deux formats**, `Details` et `Contexts` (`LegacyContexts.From`) : la 25.5 ne garde que les contextes quand elle enregistre une fiche.
- « Magique » veut dire lancer un sort, de près ou de loin. Une épée magique reste une attaque en mêlée.
- Dans `reference.json`, un effet n'a plus de `context`, sauf les traits des jobs en attente (`ReferenceFileTests.WaitingContexts`).
- Une condition illisible, ou avec un champ inconnu, **désactive son effet** et l'écrit dans le log : l'ignorer ferait toucher tous les jets.

### Données de référence en base (`/api/v2/data`)

Types d'action, caractéristiques, actions, traits, jobs et compétences sont dans SQLite, une table par sorte, les listes en colonne JSON (`ReferenceDataConfiguration`). Les modèles de `DataModel` servent directement d'entités.

- **Tout passe par `IReferenceDataSource`** et par les use cases génériques de `STS.Domain.Content` (`ICreate…`, `IUpdate…`, `IDeleteReferenceItemUseCase<T>`, `IImportReferenceDataUseCase`). `ReferenceDataRules` contrôle l'import comme l'admin : une nouvelle règle s'ajoute là.
- **`/api/data` est figé** : `DataService` sert le `data.json` de la 25.5 à l'octet près. Ne plus rien y écrire.
- **L'import est manuel** : `import-reference [--check] [--replace] [fichier]`. Il ajoute ce qui manque, sans jamais supprimer. Les éléments différents sont listés et gardés : l'admin a pu les modifier. `--replace` les remplace tous. En développement, après un changement de `reference.json`, c'est `--replace` qu'il faut. Base incomplète : `/api/v2/data` répond 503.
- `STS.Domain/Data/reference.json` a exactement le format de `/api/v2/data` (`ReferenceJson`). `tools/Update-ReferenceData.ps1` le met à jour depuis l'API.
- **Lecture stricte** : un champ inconnu du modèle est refusé, au lieu d'être perdu à l'enregistrement. Nouveau champ : l'ajouter à `DataModel`, et à une migration si c'est une colonne.
- **L'admin emploie les modèles de `DataModel`**, sans DTO à part : il renvoie l'élément entier, un champ oublié serait effacé. Il modifie une copie (`ReferenceJson.Copy`). Nouvel écran de ce genre : hériter de `ReferenceItemsViewModel<T>`, et choisir les jets avec `RollCriteriaFields`.
- Ne pas renommer un identifiant : les fiches, les traits et `LegacyContexts` s'en servent.

### Auth JWT unifiée (admin + member)

Un seul endpoint `POST /api/auth/login`. Le JWT contient :
- `ClaimTypes.NameIdentifier` = `userId` (Guid)
- `ClaimTypes.Name` = `username`
- `ClaimTypes.Role` = `"admin"` ou `"member"` (minuscules)

Policies ASP.NET Core : `"admin"` et `"member"`, déclarées dans `AuthorizationPolicies` (`STS.Api/Auth`).

`ISeedAdminUseCase` est exécuté au démarrage via `AdminSeedService` (`IHostedService`) — crée le compte admin depuis `appsettings` s'il n'existe pas.

**STS.Web :** `AuthService` parse le JWT côté client (base64 decode du payload) pour extraire `UserId`, `Username`, `Role`. Le token est gardé dans le localStorage et relu au démarrage (`TryRestoreSessionAsync`).

### Fiches personnages — accès et limites

- Lecture : tout utilisateur authentifié voit toutes les fiches
- Création : membre → 1 fiche max ; admin → 8 fiches max (appliqué côté serveur via `CreateCharacterUseCase`)
- Édition/suppression : admin → toutes les fiches ; member → les siennes uniquement (vérifié via `UserId` dans le JWT)
- Exports (PDF, Discord, fiche) : restreints au propriétaire ou à l'admin — choix d'UX, pas de protection de données (la lecture est déjà ouverte)
- `Character.UserId` est `Guid?` — null pour les fiches créées localement dans le plugin (rétrocompatibilité)

**Ajouter un champ à `Character` ou `CharacterItem`** : le plugin renvoie la fiche entière, donc une ancienne version effacerait tout champ qu'elle ne connaît pas.
- `Character.Format` dit quelle version a écrit la fiche. Il est posé tout seul à chaque écriture ; null pour la 25.5.
- Augmenter `Character.CurrentFormat`, puis reprendre le champ dans `CharacterMerge.KeepUnknown` pour les formats plus anciens. `CharacterRepository.SaveAsync` de l'API l'appelle. Les objets sont rapprochés par identifiant.
- Un champ vide envoyé par une version qui le connaît est vidé exprès : il n'est pas repris.
- Lire `Credits` et `NameWithQuantity` pour l'affichage, jamais `CompanyCredits` ou `Quantity` bruts.

**Objets à effet** : `CharacterItem.Effects` a le format des effets de trait.
- `ItemEffects.GetItemTraits` transforme les objets qui agissent en traits : le moteur ne fait pas la différence. Une arme agit seulement en main, un objet compté jamais.
- Afficher un effet avec `DescribeEffect`. Un effet illisible est coupé, signalé, et gardé dans la fiche.
- `ItemDraft` et `CharacterInventory.SaveItem` portent la saisie, pour le plugin et le site.

### ViewModel pattern (STS.Admin et STS.Web)

```
Pages/
└── FeatureName/
    ├── FeatureName.razor        ← composant fin, injecte le ViewModel
    └── FeatureNameViewModel.cs  ← toute la logique d'état et les commandes
```

**ViewModel :**
- `Action? OnStateChanged` — le composant assigne `StateHasChanged`
- `IsLoading`, `IsSaving`, `Error`, `Success` — état standard
- Commandes async appellent `Notify()` pour déclencher le re-render
- Enregistré en `AddScoped<XxxViewModel>()` dans Program.cs

### CharacterApiService (STS.Web)

Wrapper HTTP direct pour les fiches personnages — pas d'implémentation de `ICharacterRepository` (corps HTTP incompatibles entre POST et PUT). Méthodes : `GetAllAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`.

### Auth plugin (STSPlugin)

`AuthState` (singleton dans `MainDiContainer`) stocke le JWT, `TokenExpiry`, `Username`, `UserId` parsé depuis le token.

Trois use cases dans `STSPlugin.UseCases.Auth` :
- `ILoginUseCase` — POST `/api/auth/login`, parse le JWT, remplit `AuthState`
- `ILogoutUseCase` — efface `AuthState`
- `IGetTokenUseCase` — retourne le token valide, renouvelle automatiquement si expiré

Login automatique au démarrage si `PlayerUsername` + `PlayerPassword` sont renseignés dans `Configuration`. `ApiBaseUrl` remplace `BackendUrl` — toutes les URLs sont dérivées (`DataUrl`, `AuthUrl`, `CharactersUrl`).

Quand `AuthState.OnAuthChanged` se déclenche, `Plugin.cs` recharge le `CharacterRepository` (bascule Local ↔ Remote) et réassigne tous les use cases character (`private set`).

### RemoteCharacterRepository (STSPlugin)

Implémente `ICharacterRepository` via appels HTTP à `/api/characters`. Injecte le JWT via `IGetTokenUseCase` et `AuthState`. Filtre `GetAllAsync()` sur `AuthState.UserId` — le plugin n'affiche que les fiches du joueur connecté.

`SaveAsync()` détecte création vs mise à jour via GET préalable (POST si inexistant, PUT si existant).

### Interface du plugin (STSPlugin)

- **`Presentation/`** : logique pure et testée, sans type ImGui ni Dalamud. Toute condition ou tout calcul d'une vue va là. Un test ne doit jamais toucher un type Dalamud (`Configuration`, `Plugin.Log`…).
- **`Windows/`** : vues. Ni `Task.Run`, ni `await`, ni I/O. Toujours lire `plugin.XxxUseCase` au moment du clic, car `Plugin` les réassigne au changement de source ou de règles.
- **`StsWindow`** : base de toutes les fenêtres. Elle pousse le thème et le retire même après une erreur ; une fenêtre n'écrit que `DrawContent()`. Couleurs dans `UiColors`, composants dans `Widgets`.
- **`CharacterEditor.TryRun`** : seul chemin pour modifier une fiche. L'opération travaille sur une copie, qui ne remplace la fiche qu'après un enregistrement réussi. En cas d'échec, la fiche affichée ne change pas et `Error` est rempli. Une seule opération à la fois : désactiver les boutons avec `plugin.IsCharacterOperationRunning`.
- **`SheetWindow`** : fiche d'un personnage, un fichier par onglet dans `Windows/Sheet/`. Elle ne garde que l'identifiant et relit la fiche dans `CharacterStore` à chaque image ; ne jamais y stocker un `Character`. L'Aperçu passe par `CharacterDraft`, qui n'écrit que les champs modifiés ; tout le reste s'enregistre au clic.
- **Refus d'équipement** : `EquipTraitRules` (traits) et `CharacterSkills` (compétences) décident et donnent la raison, pour le plugin et le site. Ne pas recopier ces conditions dans une vue.

### Use cases plugin — sync vs async

- `GetActiveCharacterUseCase` et `SetActiveCharacterUseCase` restent **synchrones** (appelés depuis le render thread ImGui). Ils lisent `CharacterStore`, sans appel au repository.
- Tous les autres use cases character sont **async**.
- Les modifications passent par `CharacterEditor`, le rechargement, la création et la suppression par `CharacterRoster`.
- `CharacterStore` prévient `Plugin`, qui met à jour le moteur et les fenêtres sur le fil du jeu.

### Décorateur Discord

`AddDiscordBot()` doit être appelé **après** les enregistrements des use cases dans `Program.cs`. Créer ou modifier un article de règles dans l'admin le publie aussi sur Discord.

### Thread safety dans l'API

`UserRepository` et `CharacterRepository` utilisent `SemaphoreSlim(1,1)`. **Ne jamais appeler une méthode qui acquiert le lock depuis une méthode qui le détient déjà** — risque de deadlock. Utiliser une méthode privée interne sans lock pour les opérations imbriquées.

Pattern correct :
```csharp
public async Task SaveAsync(Character character)
{
    await _lock.WaitAsync();
    try   { await SaveInternalAsync(character); }   // interne, sans lock
    finally { _lock.Release(); }
}

private async Task SaveInternalAsync(Character character) { ... } // pas de lock ici
```

### Chemins de fichiers JSON (STS.Api)

```json
"Data": {
  "UsersFilePath": "/data/users.json",
  "CharactersFilePath": "/data/characters.json",
  "QuickLinksFilePath": "/data/quick-links.json",
  "SiteSettingsFilePath": "/data/site-settings.json"
}
```

Variables d'environnement Docker : `Data__UsersFilePath=/data/users.json`, etc.

---

## Pièges ImGui connus (STSPlugin)

- **`BeginTabBar` + drag-and-drop = crash.** Remplacer par un toggle `_activeTab` (int) géré manuellement.
- **Taille des champs de texte** : ImGui compte en octets et coupe sans prévenir un texte trop long. Passer par `Widgets.TextField` / `TextArea`, qui utilisent `TextCapacity`.
- **Popups modales** : `ModalPopup` ou `ConfirmPopup`, dessinées en fin de fenêtre, hors de tout `PushID`.
- **Textes des joueurs et des données** : `TextUnformatted` (déjà fait par `Widgets`).
- L'interface affiche ce que le moteur rend, sans rien corriger.

---

## Tests

- Framework : **xUnit + FluentAssertions**
- **Pas de framework de mock** — fakes écrits à la main
- `STS.Domain.Tests` teste le domain ; `STS.Api.Tests` teste l'infrastructure API ; `STSPlugin.Tests` teste la logique du plugin isolée de Dalamud
- Lancer les tests : `dotnet test`

---

## Docker & déploiement

- Déploiement sur OVH VPS via Docker ; reverse proxy **Nginx** sur le VPS (HTTPS Let's Encrypt)
  - Nginx proxy `api.nlrp.fr`/`admin.nlrp.fr` → `127.0.0.1:8080`, `nlrp.fr` → `127.0.0.1:8081`
  - Nginx transmet `X-Forwarded-For` et `X-Forwarded-Proto`
- SSH sur le port **22**, authentification par clé uniquement
- **Ne jamais publier un port Docker sur `0.0.0.0`** — toujours `127.0.0.1` (Docker contourne ufw)
- Volume `sts-db` (`/data/`) : `sts.db`, `data.json` (figé, pour les plugins 25.5), `users.json`, `characters.json`, `quick-links.json`, `site-settings.json`
- Les fichiers JSON sont créés automatiquement au premier write
- **Configuration ForwardedHeaders** : définir `ForwardedHeaders__KnownNetworks__0` **remplace** la valeur par défaut `172.16.0.0/12` (ne complète pas la liste). Pour ajouter des réseaux, il faut répéter la plage Docker : `ForwardedHeaders__KnownNetworks__0=172.16.0.0/12`, `ForwardedHeaders__KnownNetworks__1=10.0.0.0/8`, etc.

---

## Blazor — pièges connus

- Paramètre de composant de type `string` : écrire `Message="@_message"`. Sans `@`, c'est le texte « _message » qui s'affiche.
- `section` est un mot-clé réservé dans les directives Razor — renommer toute variable portant ce nom.
- `@namespace` obligatoire dans les composants dont le dossier crée une collision de nom avec Blazor.
- Pour du JS réagissant à des éléments chargés dynamiquement, utiliser un `MutationObserver`.
- En Blazor WASM, `Scoped` se comporte comme `Singleton` — ne pas enregistrer en `Singleton` un service qui dépend de `HttpClient` (enregistré en `Scoped`).
- **`_Imports.razor` dans STS.Web** — centraliser les `@using` récurrents :
  ```razor
  @using Sts.Domain
  @using Sts.Domain.Character
  @using Sts.Domain.User
  @using STS.Web.ViewModels
  @using STS.Web.Services
  ```

## BCrypt

Le package NuGet s'appelle **`BCrypt.Net-Next`** (pas `BCrypt.Net`). L'appel se fait via le chemin complet pour éviter l'ambiguïté entre le namespace et la classe :

```csharp
// ✅ Correct
BCrypt.Net.BCrypt.HashPassword(plaintext, workFactor);
BCrypt.Net.BCrypt.Verify(plaintext, hash);

// ✅ Aussi valide — alias
using BC = BCrypt.Net.BCrypt;
BC.HashPassword(plaintext, workFactor);

// ❌ Éviter — crée une ambiguïté
using BCrypt.Net;
BCrypt.HashPassword(...); // erreur de compilation
```

---

## CSS / Frontend (STS.Web)

- Thème bleu-nuit : `--bg-deep`, `--bg-surface`, `--bg-card`, `--teal`, `--ice`, `--moon`, `--amber`, `--purple`
- Classes utilitaires : `sts-card`, `sts-card-accent`, `sts-nav`, `sts-btn`, `sts-btn-primary`, `sts-btn-ghost`, `sts-input`, `sts-label`, `sts-field`, `sts-modal`, `sts-modal-backdrop`, `sts-rank-btn`, `sts-section-title`, `sts-back-link`
- Pas de Bootstrap côté `STS.Web` — CSS custom uniquement
- Valider les changements dans les DevTools avant de committer

---

## Pièges connus — leçons des revues de code

Erreurs déjà rencontrées sur ce projet. À relire avant d'écrire du code.

### Architecture
- **Partir de l'existant avant de créer quoi que ce soit** : interfaces du domain, repositories, use cases, `MainDiContainer`. Un accès à des données = un repository ; une opération = un use case. Un « service » n'est justifié que pour une responsabilité de présentation (ex. textures).
- **Plugin : tout accès aux données gère les deux modes**, Local **et** Remote, sur le modèle de `LocalCharacterRepository` / `RemoteCharacterRepository` : fabriqué par `MainDiContainer`, remis à zéro dans `ReloadCharacterRepository`, réassigné par `Plugin` au changement de mode.
- **Le domain ne fait aucune I/O** (fichiers, HTTP) : passer par une interface du domain, implémentée dans `STS.Infrastructure` (API) ou `STSPlugin/Repository` (plugin).
- **Règles métier partagées = une seule source dans le domain** (`CharacterLimits`, `CharacterImageRules`), utilisée par l'API et le plugin. Pas de valeur en dur dupliquée. Exposer les collections en lecture seule.
- **Vérifier le contenu réel d'un fichier avant de le déplacer ou de le citer** (fichiers vides, code mort, classe non référencée).
- **Contrôles d'accès dans le domain** (`CharacterAccess`), pas recopiés dans chaque endpoint.

### Effets de trait et données de référence
- **Un effet = ce qu'il change (`TraitEffectType`) + son moment (`EffectTrigger`)**. Ne pas créer un type qui mélange les deux. Les moments possibles par type sont dans `TraitEffectRules.TriggersOf`, une seule fois pour le plugin, l'API et l'admin.
- **Valeur signée** : `Successes` -1 est un malus, `Threshold` -1 rend le jet plus facile.
- **Déclaration d'un trait** : `activation` (`mode` + `label`). Un nouveau mode s'ajoute à `ActivationMode`, pas dans un champ à part.
- **Ajouter un champ à un trait, un effet ou une condition** : le plugin déjà installé coupe l'effet et l'écrit dans le log (`UnknownFields`). C'est voulu : l'ignorer appliquerait l'effet trop souvent. Changer le **type** d'un champ existant, lui, rend tout le fichier illisible pour les anciens plugins : ne pas le faire après la 26.
- **`STS.Api/data.json` est au format figé de la 25.5** : ne jamais le lire avec `DataModel`, qui suit la version en cours.
- **Un nom inconnu n'est jamais remplacé par une autre valeur** : lire les énumérations avec `EnumNames`, sans `_ =>` par défaut.
- **Trait à un seul jet** (`NextRoll`) : armé, dépensé et rendu dans `CombatSession`. Le moteur reçoit deux listes de traits, celle du prochain jet et celle d'un reroll du jet affiché (`SetEquippedTraits`).
- **`/random N`** : le jeu écrit « Lancer d'un dé 3 ! Vous obtenez un 2 ! », de 1 à N, jamais 0. `RandomRollReader` refuse un `/random` d'une autre sorte que celui attendu.
- **Tout `/random` passe par `Plugin.SendRandom`** : le jeu ignore sans rien dire celui qui suit le précédent de moins d'une seconde (`RandomCooldown`). Un bouton qui lance des dés se grise avec `LaunchObstacle`.
- **Limite d'usage** : `UsageLimit` (nombre + période), avec `Label` et `ShortLabel`. Pas de libellé recopié dans les exports ou les pages.
- **Équipement d'un trait** : `EquipTraitRules` (domaine), appelé par le plugin et par le site.

### Concurrence et cycle de vie (plugin)
- **`Draw()` est appelé à chaque image** : jamais d'`await` ni d'I/O dedans ; lancer en arrière-plan et afficher un placeholder ; **mémoriser les échecs** pour ne pas relancer une requête à chaque image.
- **Textures Dalamud (`IDalamudTextureWrap`)** : toujours `Dispose` ; libération sur le fil UI (file traitée dans `DrawUi`) ; tout libérer au `Dispose` du plugin. Utiliser le type réel (`texture.Handle`), jamais la réflexion.
- **Chargement asynchrone invalidable** : numéro de version par entrée ; un résultat arrivé après invalidation (ou après `Dispose`) est libéré, pas affiché.
- **Pas d'effets de bord dans les lambdas de `ConcurrentDictionary.AddOrUpdate` / `GetOrAdd`** (elles peuvent s'exécuter plusieurs fois). Pour un petit cache, préférer `Dictionary` + un seul `lock`.

### HTTP
- **Ne jamais renvoyer un flux lié à une `HttpResponseMessage` libérée** : lire les octets (`ReadAsByteArrayAsync`) avant la sortie du `using`.
- **Appels authentifiés du plugin** : token via `IGetTokenUseCase`, posé sur un `HttpRequestMessage` (jamais dans `DefaultRequestHeaders` d'un client partagé). Sans token : erreur claire, pas d'appel.
- **Toujours vérifier le statut de la réponse** et remonter le motif renvoyé par l'API (`{ "error": … }`).
- **Un `HttpClient` statique partagé** par classe, pas un par instance.

### UX plugin
- **Toute erreur que le joueur doit voir est affichée dans la fenêtre**, pas seulement dans `Plugin.Log`. Désactiver le bouton pendant une opération en cours.
- **Pas d'emoji dans les libellés ImGui** (absents de la police Dalamud) : utiliser FontAwesome via `ImGuiComponents.IconButton`.
- **Pas de « moins » typographique (U+2212) ni de flèche dans ImGui** : la police du jeu les affiche « = ». Écrire `-` et tourner la phrase autrement. Le chat, lui, affiche les flèches.
- **Sélection de fichier** : `FileDialogManager` de Dalamud (`Dalamud.Interface.ImGuiFileDialog`), avec filtre groupé (`"Images{.png,.jpg,.jpeg,.webp}"`) et `Draw()` appelé à chaque image.

### API, sécurité et configuration
- **Un singleton n'est créé qu'à sa première utilisation** : si sa construction doit bloquer le démarrage (validation), forcer sa résolution juste après `builder.Build()`.
- **Droits des routes** : `RequireAuthorization()` accepte n'importe quel compte connecté. Utiliser `RequireAuthorization(AuthorizationPolicies.Admin)`, sauf besoin d'un joueur. Toute famille de routes s'ajoute dans `MapStsEndpoints` ; `EndpointAuthorizationTests` échoue si une route ouverte n'est pas dans sa liste.
- **Secrets** : jamais leur valeur dans un message d'erreur ni un log, seulement le nom de la clé (`SecretValidator`).
- **Fichiers JSON** : écrire via `AtomicFile` ; ne jamais continuer avec un modèle vide si le fichier est illisible.
- **Rate limiting** : une seule politique par endpoint (`RequireRateLimiting` ne se cumule pas — chaîner dans un `GlobalLimiter`) ; `RejectionStatusCode = 429` explicite (503 par défaut).
- **`JsonSerializerOptions.Web` est en lecture seule** : ne pas la modifier.

### Tests
- **Tester le vrai code, pas le fake** : la logique du stockage fichier se teste sur un dossier temporaire (`STS.Api.Tests`), pas via `FakeCharacterImageStorage`.
- **Isoler la logique du plugin de Dalamud** (classes pures, génériques si besoin) pour la tester dans `STSPlugin.Tests`.
- Pas de tests en double (mêmes entrées, même attendu).

### Dépôt
- **`global.json` impose le SDK .NET 10**, comme la CI et Docker. Le SDK 11 laisse un `dotnet.js.gz` périmé dans l'admin (404 et erreurs d'intégrité). Si ça arrive : supprimer `STS.Admin/bin` et `STS.Admin/obj`.
- **`STS.Api/data/*.json` sont versionnés** : ne pas commiter les modifications faites pendant un test local.
- **Un build Release met à jour `repo.json`** : ne le commiter que si le changement de version est voulu.

---

## Workflow attendu

1. **Toujours demander le fichier actuel avant de patcher.**
2. Poser des questions de clarification avant de coder sur des tâches non triviales.
3. Livraison incrémentale : un fichier à la fois, tester entre chaque étape.
4. Output minimal et ciblé — ne pas régénérer le code environnant si ce n'est pas demandé.