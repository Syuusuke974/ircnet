# ASHVEIL — projet Unity (squelette)

Squelette du projet décrit dans le document « ASHVEIL — Architecture du projet » (livrable 2).
Il contient les assemblies, les classes de base et les définitions de contenu ; le combat complet
sera porté depuis le prototype web (`../prototype/index.html`) dans le livrable 3.

## Ouvrir le projet

1. Unity Hub → *Add project from disk* → ce dossier `ashveil/unity/`, avec **Unity 6 LTS**.
   Unity crée `ProjectSettings/` et `Packages/` au premier lancement.
2. Ajouter par le Package Manager :
   - Universal RP (puis assigner un URP Asset dans *Graphics*) ;
   - Addressables ;
   - Input System ;
   - Netcode for GameObjects et Relay (co-op, plus tard) ;
   - Adaptive Performance (Android, qualité adaptative) ;
   - Test Framework (déjà présent par défaut).
3. *Window → General → Test Runner → EditMode → Run All*.

## Ce qui est là

| Dossier | Contenu |
| --- | --- |
| `Code/Core` | `EventBus` (struct typés, distribution après le tick), `StateMachine`, `FixedTicker` (60 Hz, 4 ticks rattrapés au plus), `Rng` déterministe, `Pool` |
| `Code/Data` | ScriptableObjects : `ClassDef`, `ActionDef` (frame data), `SkillDef`, `MonsterDef`, `BehaviourDef`, `ItemDef`, `LootTableDef`, `EnhancementDef`, `FeelProfile`, `EncounterDef`, `ZoneDef`, avec validateurs d'éditeur |
| `Code/Logic` | événements de combat, `InputCommand` et tampon d'entrée de 8 frames, `DamageFormula` et `Posture` (formules du GDD), `EnhancementRules` (+0 à +15, Ferveur, plancher +12) |
| `Code/View` | `FeelDirector` (écoute l'event bus), `CameraShake` |
| `Code/Platform` | `AdaptiveQuality` (images/s sur 5 s + thermique, remontée après 30 s stables) |
| `Code/Boot` | `GameBootstrap`, racine de composition |
| `Tests/EditMode` | 14 tests : formules, amélioration comparée à `design/balance.json`, event bus, horloge, machine à états |

Les dossiers `Net/`, `Backend/`, `Content/`, `Art/`, `Scenes/`, `Settings/`, `Tools/` et `Server/`
sont réservés ; leur rôle est décrit dans le document d'architecture.

## Règle de dépendance

`Core` ← `Data` ← `Logic` ← `View` ; `Boot` connaît tout. Une dépendance interdite ne compile pas
(références des `.asmdef`). La Logic n'utilise aucun `MonoBehaviour` et se teste sans scène.

## Vérification hors Unity

Core et Logic sont du C# pur : ils compilent et leurs tests passent avec .NET 8 + NUnit.
Le reste a été compilé contre une imitation minimale de l'API Unity, pas encore dans l'éditeur.
