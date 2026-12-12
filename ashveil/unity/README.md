# ASHVEIL — projet Unity

Projet décrit dans le document « ASHVEIL — Architecture du projet » (livrable 2). Il contient les
assemblies, le Core, les définitions de contenu et **le combat de la vertical slice, porté depuis le
prototype web** (`../prototype/index.html`) : Lame Écarlate, forêt de brume, 3 vagues, Mère-Ronces.

## Ouvrir et jouer

Ce dossier est un projet Unity complet (`Assets/`, `Packages/manifest.json`,
`ProjectSettings/ProjectVersion.txt`) : il s'ouvre tel quel, sans rien copier.

1. Unity Hub → **Add → Add project from disk** → choisir ce dossier (`ashveil/unity`).
   Le projet vise Unity 6 LTS (6000.0) ; si une autre version de Unity 6 est installée, Hub propose
   de l'utiliser et met à jour URP tout seul.
2. Ouvrir le projet. Unity installe les paquets du manifeste (URP, Input System, Test Framework,
   intégrations Visual Studio et Rider). Si Input System demande d'activer ses backends et de
   redémarrer, accepter (l'ancien Input Manager reste un repli qui marche aussi).
3. À la première ouverture, `Code/Editor/ProjectBootstrap.cs` configure le projet :
   - crée et active le pipeline URP (`_Ashveil/Settings/Ashveil_URP.asset`) ;
   - exporte le contenu du prototype en assets (`_Ashveil/Content/Slice/`) ;
   - crée la scène `Scenes/Sandbox_Combat.unity`, l'ajoute au build et l'ouvre.

   Chaque étape est sautée si son résultat existe déjà.
4. **Play**, puis à l'écran titre : **Combattre** (3 vagues puis le boss) ou **Boss direct**.
   Le menu **Ashveil → Vertical slice → Jouer le combat** fait la même chose depuis n'importe quelle scène.

Unity crée au passage les fichiers `.meta`, `Packages/packages-lock.json` et le reste de
`ProjectSettings/` : ils sont à committer. `Library/`, `Temp/`, `Logs/` et `UserSettings/` sont ignorés.

Plus tard : Addressables, Netcode for GameObjects et Relay, Adaptive Performance.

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
| `Code/Editor` | `ProjectBootstrap` (configuration à la première ouverture) ; menus « Ashveil → Vertical slice » : export du contenu, création de la scène |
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
- **Projet** : `Packages/manifest.json` et `ProjectBootstrap` ont été écrits sans pouvoir joindre le
  registre de paquets Unity : les versions sont celles de Unity 6000.0 LTS, que Unity remonte
  d'elle-même pour une version plus récente.
- **Pas encore fait** : ouvrir le projet dans Unity 6. Les shaders, le rendu, les poses et la
  prise en main n'ont donc pas été vus à l'écran ; c'est la prochaine étape.
