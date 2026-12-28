# STS — Roadmap

## 🐛 Bugs connus

### Plugin Dalamud
- [x] Les boutons de roll bypassent `StartRoll()`/`StartReroll()` → toujours en mode Internal RNG
- [x] Advantage/Disadvantage non supporté en mode GameRandom (second jeu de dés jamais sourcé depuis le jeu)
- [x] Mode remote : `_selectedId` pointe vers un Id local qui n'existe pas côté serveur
- [x] `PUT RemoteCharacterRepository` ignore le statut de la réponse
- [ ] Portrait modifié depuis le site ne s'affiche qu'au redémarrage du plugin (cache de session — v2 : bouton refresh ou TTL)
- [x] `Plugin.cs`, `OnChatMessage` : le log Debug contient l'expéditeur et le texte de chaque message, tells compris → ne garder que le `logKind` (non urgent)

### Règles du jeu (plugin) — à revoir ensemble
- [x] Malus des trois Spécialistes jamais appliqués (contextes comme `attaque_non_distance` absents des actions)
- [x] Rerolls contextuels des traits d'origine calculés mais jamais accordés
- [x] Reroll en mode interne : perd le palier 8 d'une arme non maîtrisée
- [x] Trait Vagabond sans effet : le moteur ignore `BonusPalier`
- [x] `data.json` : Briseur des Cieux, Flamme de la Vie et Transe-Primordiale n'ont qu'un niveau 3 mais s'apprennent au niveau 1 (`startLevel` manquant ?)

### API
- [ ] `UserRepository.CreateAsync` : `catch { return null; }` avale les exceptions sans log

### Doc de dev
- [x] README : port API incorrect (7144 au lieu de 50310)
- [x] Admin servi par l'API : 404 sur ses fichiers en local (SDK .NET 11, `global.json` impose le 10)

---

## 🩹 Version 26.0.1 — Export des fiches

Aucun de ces points n'est apparu avec la 26.

- [ ] **Copie vers Discord en plusieurs messages** — Discord limite un message à 2 000 caractères. Un bouton par message, coché une fois copié ; coupure entre deux rubriques, sinon entre deux éléments. Une fiche courte se copie en une fois. Maquette d'abord
- [ ] Même découpage pour l'export Discord du site
- [ ] Un seul code pour l'export Discord, aujourd'hui écrit deux fois (plugin et `STS.Export`)
- [ ] Rerolls : compter ceux des traits et des objets dans l'export Discord, les PDF et sur le site (seul le rang est compté)
- [ ] Descriptions sur plusieurs lignes : mettre chaque ligne en citation, pas seulement la première
- [ ] Identité et histoire : les sortir du bloc de code, où Discord affiche les `**` tels quels

---

## 🎯 V1 — Features en attente

Objectif : fiche personnage complète et utilisable en event.

- [x] **Image de personnage** — upload depuis STS.Web et le plugin Dalamud, affichée sur la fiche
- [x] **Stats visibles** — rang, palier, rerolls, réputation, avoirs de compagnie
- [x] **Quantité des objets** — « Potion de soin ×3 », bouton « Utiliser » dans le plugin
- [x] **Objets à effet** — réussites, avantage ou reroll sur les jets choisis ; création et modification dans une seule fenêtre, plugin et site
- [x] **Capacités par rang** — liste rang 1, rang 2, rang 3 avec descriptions
- [x] **Traits** — liste des traits équipés avec descriptions
- [ ] **Possessions uniques** — liste dédiée (distincte de l'inventaire général). L'inventaire distingue déjà les objets uniques de ceux qui se comptent
- [ ] **Export depuis STS.Admin** — PDF, Markdown, JSON par fiche
- [x] **Amélioration visuelle STS.Web** — rendu fiche plus riche, mise en page soignée
- [x] **Session persistante STS.Web** — localStorage pour le JWT
- [x] **Vue fiches dans STS.Admin** — liste de toutes les fiches + modération (certifications, rang)

---

## 🗃️ Données
- [x] Accents manquants dans les données de référence
- [x] `import-reference` : ajoute seulement par défaut, remplace avec `--replace`
- [ ] Fichiers d'exemple pour `STS.Api/data/*.json` (actuellement versionnés et modifiés à chaque test local)
- [ ] Migration `users.json` → SQLite
- [ ] Migration `characters.json` → SQLite
- [ ] Migration `quick-links.json` + `site-settings.json` → SQLite
- [x] Migration des données de référence (jobs / traits / capacités / actions) → SQLite

---

## 🐳 Infrastructure
- [x] Configuration Docker (API + Admin + Discord bot)
- [x] Déploiement sur VPS OVH + nom de domaine (Nginx reverse proxy)
- [x] Ports Docker limités à `127.0.0.1`
- [x] Rate limiting sur `/api/auth/login` (5 req/min/IP + 4 BCrypt simultanés)
- [x] ForwardedHeaders configurés pour Nginx
- [x] Migration .NET 10 (tous les projets + Dockerfile + CI)
- [ ] Environnement de staging / review
- [ ] Procédure de lancement local (Docker / dotnet run) documentée et testée
- [ ] Dockerfile : supprimer `COPY STS.Api/data.json ./data.json` quand plus aucun joueur n'est en 25.5 (`/api/data`)

### CI et publication
- [x] Lancer tous les tests à chaque push
- [x] Tag `v*` : lancer les tests avant de créer la release et de déployer l'API et le site
- [x] Tag `v*` : vérifier que le tag, `Directory.Build.props` et `repo.json` portent la même version, et que le zip contient les DLL attendues (reprendre `scenelog.yml`)
- [ ] `repo.json` : n'annoncer la version sur `master` qu'une fois le zip en ligne. Aujourd'hui, l'ordre se respecte à la main : tag, release terminée, puis fusion sur `master`
- [ ] Ne redéployer l'API et le site que s'ils ont changé

---

## 🔌 Plugin Dalamud
- [x] `RemoteJsonDataSource` + `CachedDataSource` — consommation de l'API
- [x] `LocalCharacterRepository` async — fiches personnages locales
- [x] Use cases character async — pattern cache UI pour le render thread ImGui
- [x] `RemoteCharacterRepository` — synchronisation fiches depuis l'API, filtre sur `UserId`
- [x] Auth du plugin vers l'API (`ILoginUseCase`, `ILogoutUseCase`, `IGetTokenUseCase`, `AuthState`)
- [x] **Portraits** — affichage (cache mémoire, textures Dalamud), upload (local + remote), suppression avec la fiche
- [x] **Refonte de l'interface** — thème commun, onglets Dés / Historique / Personnages, raccourcis, réglages et nouvelle fiche (Aperçu, Traits, Compétences, Inventaire)
- [x] **Règles de la 26** — type d'attaque et de défense, environnements, connaissances par sujet, arme du job offerte, postures, coups uniques, utilisations limitées
- [ ] Fenêtre de choix du jet : ergonomie à retravailler
- [ ] Barre de raccourcis (quickbar) : à revoir, elle n'apporte plus grand-chose depuis la 26. À étudier avec la fenêtre de choix du jet
- [ ] Ligne « Bonus » de l'onglet Dés : à revoir à l'usage
- [ ] Ménagerie du Dresseur : liste de créatures sur la fiche
- [ ] Champ Histoire : retour à la ligne automatique pendant la saisie
- [ ] 🖼️ Portrait capture — détection GPOSE via `ICondition` (déféré)

---

## 📖 SceneLog (idées après la 1.0)
- [ ] **Emotes longues envoyées en deux** — trouver une technique pour les recoller. Déjà fait : numérotation `(1/2)`, marqueurs (`>`, `+`, `(suite)`…), ou premier message d'au moins 400 octets sans ponctuation finale. Reste le cas sans aucun de ces indices
- [ ] **Ajouter un terme à un wiki** — sélectionner un terme dans une scène pour l'envoyer vers un wiki ou un autre outil (à voir plus tard)

---

## 👤 Authentification & Utilisateurs
- [x] Auth unifiée admin/member (`POST /api/auth/login`, JWT avec rôle)
- [x] Seed admin au démarrage depuis `appsettings`
- [x] Validation des secrets au démarrage (JWT + mot de passe admin, placeholder + longueur min)
- [x] Gestion des utilisateurs dans STS.Admin (créer, reset mot de passe, supprimer)
- [x] Login modal dans STS.Web (`AuthService` avec parsing JWT)
- [x] Cookie/localStorage — persister le JWT + username après refresh
- [ ] Modération officier — rôle intermédiaire entre admin et member

---

## 📋 Fiches personnages
- [x] Modèle `Character` avec `UserId` (rétrocompat plugin)
- [x] API CRUD personnages avec contrôle d'accès centralisé (`CharacterAccess`)
- [x] Limite de création côté serveur (1 max member, 8 max admin — `CharacterLimits`)
- [x] Liste et détail des fiches sur STS.Web (données de référence résolues)
- [x] Création de fiche sur STS.Web et dans le plugin
- [x] Édition complète sur STS.Web (traits, compétences, certifications, inventaire)
- [ ] Synchronisation des fiches persos → Discord

---

## 📡 Synchronisation Discord
- [ ] Synchronisation des données de référence (jobs / traits / capacités) → Discord

---

## 🎲 Gameplay (à affiner)
- [ ] Historique des jets par personnage / session
- [ ] Notion de session active avec GM désigné

---

## 🔔 Temps réel (à étudier)
- [ ] Notification Plugin ← Discord/Site lors d'un jet distant

---

## 🧪 Technique transverse
- [x] Tests STS.Domain.Tests (domain : use cases, limites, CharacterAccess, CharacterImageRules)
- [x] Tests STS.Api.Tests (infrastructure : AtomicFile, DataService chargement, FileSystemCharacterImageStorage, SecretValidator)
- [x] Tests STSPlugin.Tests (logique plugin pure : PortraitCache, décorateur suppression)
- [x] Tests de `CharacterRepository`
- [ ] Tests de `UserRepository`
- [ ] Tests de AdminSeedService / SeedAdminUseCase
- [ ] Tests pour HttpDataSource
- [x] Audit architectural traité (namespaces restants au fil de l'eau)
- [ ] Mise à jour du `CLAUDE.md` à chaque évolution majeure
