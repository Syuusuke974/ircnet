# ASHVEIL — projet Unity

Projet décrit dans le document « ASHVEIL — Architecture du projet » (livrable 2). Il contient les
assemblies, le Core, les définitions de contenu et **le combat de la vertical slice, porté depuis le
prototype web** (`../prototype/index.html`) : Lame Écarlate, forêt de brume, 3 vagues, Mère-Ronces.

## Ouvrir et jouer

1. Unity Hub → *New project* → modèle **Universal 3D** (Unity 6 LTS), puis copier le dossier
   `Assets/` de ce dépôt dans le projet créé. (On peut aussi ouvrir ce dossier directement :
   Unity crée `ProjectSettings/` et `Packages/` ; il faut alors ajouter URP et assigner un URP Asset.)
2. Package Manager : **Input System** (recommandé, sinon l'ancien Input Manager sert de repli),
   Test Framework (présent par défaut). Plus tard : Addressables, Netcode for GameObjects et Relay,
   Adaptive Performance.
3. Menu **Ashveil → Vertical slice → Jouer le combat**. La première fois, il exporte le contenu en
   assets (`Assets/_Ashveil/Content/Slice/`), crée la scène `Scenes/Sandbox_Combat.unity`, l'ajoute
   au build, puis lance Play.
4. À l'écran titre : **Combattre** (3 vagues puis le boss) ou **Boss direct**.

Tests : *Window → General → Test Runner → EditMode → Run All* (28 tests).

### Commandes

| Action | Clavier | Manette | Tactile |
| --- | --- | --- | --- |
| Bouger | ZQSD / WASD (touches physiques), flèches | stick gauche | joystick flottant, moitié gauche |
| Attaque (combo A1→A5, A5 bis après une pause) | J | A | bouton rouge |
| Esquive (parfaite au dernier moment) | K ou Maj | B | bouton cyan |
| Fente · Tourbillon · Lanceur | U · I · O | X · LB · RB | arc de boutons |
| Couperet (maintenir pour charger, 3 niveaux) | L | RT | maintenir |
| Éveil (jauge pleine) | Espace | LT | bouton or |
| Exécution (posture brisée) | E | Y | bouton qui apparaît |
| Cibler | clic sur un monstre | — | toucher un monstre |
| Pause · recommencer | Échap ou P · R | Start | — |

Avec l'ancien Input Manager, Unity lit les caractères : en AZERTY, utiliser les flèches.

## Ce qui est là

| Dossier | Contenu |
| --- | --- |
| `Code/Core` | `EventBus` (struct typés, distribution après le tick), `StateMachine`, `FixedTicker` (60 Hz, 4 ticks rattrapés au plus), `Rng` déterministe, `Pool` |
| `Code/Data` | ScriptableObjects : `ClassDef`, `ActionDef` (frame data, trajectoire de lame, ruée, projection…), `SkillDef`, `MonsterDef` (gabarit, cerveau), `BehaviourDef`, `ItemDef`, `LootTableDef`, `EnhancementDef`, `FeelProfile`, `EncounterDef` (vagues, boss, invocation, reflet), `ZoneDef` |
| `Code/Logic` | formules du GDD (`DamageFormula`, `Posture`, `EnhancementRules`), `InputCommand`, événements de combat |
| `Code/Logic/Sim` | **simulation du combat, en C# pur** : `CombatWorld` (joueur, combo, esquive parfaite et riposte, compétences, Couperet chargé, Éveil, rang de style, posture et exécutions, 6 cerveaux de monstres, boss en 2 phases, vagues, butin), specs de contenu, `ContentFromDefs` (ScriptableObjects → specs) |
| `Code/View/Combat` | `CombatSandbox` (racine de la scène), `WorldPresenter` (modèles, poses, zones d'attaque, butin, caméra, lumière), `FxPresenter` (arcs de lame, ondes, particules, ronces, fantômes), `CombatHud` (IMGUI), `SandboxInput` (clavier, manette, tactile), `SfxSynth` (sons synthétisés) |
| `Code/View/Combat/Procedural` | maillages et modèles procéduraux repris nombre pour nombre du prototype, fusionnés par os (un renderer par membre) |
| `Code/View/Feel` | `FeelDirector`, `CameraShake` |
| `Code/Platform` | `AdaptiveQuality` (images/s sur 5 s + thermique) |
| `Code/Boot` | `GameBootstrap`, racine de composition du jeu complet |
| `Code/Editor` | menus « Ashveil → Vertical slice » : export du contenu, création de la scène |
| `Art/Shaders` | `AshveilToon` (3 bandes, liseré, contour en coque inversée, flash de coup) et `AshveilFx` (effets transparents) ; une sous-passe URP et une sous-passe pipeline intégré |
| `Tests/EditMode` | 28 tests : formules, amélioration comparée à `design/balance.json`, Core, combat (combo, esquive parfaite, posture et exécution, Couperet, phase 2, déterminisme, bot sur 10 graines), aller-retour contenu ↔ assets |

## Contenu sans code

`Content/Slice/` contient une action par coup (`Action_a1` … `Action_counter`), un monstre par type,
les quatre compétences, la classe `Class_LameEcarlate` et la rencontre `Encounter_ForetDeBrume`.
Le `CombatSandbox` de la scène les lit au lancement ; un champ vide garde la valeur du prototype.

- Régler un coup, un monstre, une vague, la taille de l'arène : modifier l'asset, relancer Play.
- Ajouter un monstre : nouveau `MonsterDef` avec un cerveau existant (`Rodeur`, `Champi`,
  `Gardien`, `Chasseur`, `Reine`, `Ombre`), le placer dans une vague de l'`EncounterDef`.
- Changer le boss, ce qu'il invoque ou son reflet : champs de l'`EncounterDef`.
- Revenir aux valeurs du prototype : *Ashveil → Vertical slice → Réexporter le contenu*.

Ce qui demande encore du code : un nouveau cerveau de monstre (les six de la slice sont en C# ;
`BehaviourDef` les remplacera), un nouveau rôle d'action (la simulation connaît les rôles du combo,
de la riposte et des quatre compétences), les modèles 3D (procéduraux pour l'instant, prefabs
Addressables ensuite).

## Règle de dépendance

`Core` ← `Data` ← `Logic` ← `View` ; `Boot` et `Editor` connaissent tout. Une dépendance interdite ne
compile pas (références des `.asmdef`). La Logic n'utilise aucun `MonoBehaviour` : la View lit l'état
de `CombatWorld` et écoute l'`EventBus`, elle n'écrit jamais dans la simulation.
Une partie se rejoue à l'identique avec la même graine et les mêmes `InputCommand` (testé).

## Ce qui a été vérifié, et comment

- **Core et Logic** (simulation comprise) compilent et passent leurs tests avec .NET 8 + NUnit, sans Unity.
  Un bot simple qui joue les 3 vagues puis le boss atteint la Mère-Ronces avec 10 graines sur 10
  et la bat 4 fois sur 10, avec les PV du prototype.
- **Data + Logic + tests** passent aussi avec une imitation minimale de `ScriptableObject` (28/28).
- **Tout le code** (View, Editor, tests compris) compile contre les assemblies de référence de Unity
  2021.3 (API identique à Unity 6 pour ce qui est utilisé), avec l'Input System, avec l'ancien Input
  Manager, et en build joueur sans éditeur.
- **Pas encore fait** : ouvrir le projet dans Unity 6. Les shaders, le rendu, les poses et la
  prise en main n'ont donc pas été vus à l'écran ; c'est la prochaine étape.
