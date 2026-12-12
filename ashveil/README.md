# ASHVEIL : Les Lames du Crépuscule

ARPG mobile 3D (paysage), style manga cel-shadé, combat hack'n'slash nerveux,
inspiré du *feeling* des MMORPG dark fantasy des années 2000. Univers 100 % original.

## Contenu

| Chemin | Rôle |
| --- | --- |
| `design/balance.py` | Modèle d'équilibrage : courbe d'XP, PV des monstres, simulation de l'amélioration +0→+15, tables de butin |
| `design/balance.json` | Chiffres générés par le modèle, source unique pour le GDD et le futur prototype |
| `prototype/index.html` | Prototype jouable web (Three.js) : Lame Écarlate, forêt de brume, 3 vagues, boss Mère-Ronces |
| `unity/` | Projet Unity 6, à ouvrir directement depuis Unity Hub (configuration automatique) : assemblies, Core, Data, Logic, combat de la vertical slice porté du prototype (simulation C# pure, View procédurale, scène `Sandbox_Combat`), 28 tests EditMode |

Le Game Design Document (livrable 1), l'architecture (livrable 2) et la roadmap (livrable 4) sont des documents Claude Docs ;
les chiffres du GDD viennent de `balance.json`.

## Régénérer les chiffres

```sh
python3 ashveil/design/balance.py
```

## Livrables

1. Game Design Document : fait (v0.1)
2. Architecture du projet : fait (document + squelette `unity/`)
3. Vertical slice jouable : prototype web fait ; combat porté dans Unity 6 (simulation testée, View compilée, pas encore lancée dans l'éditeur)
4. Roadmap jusqu'au lancement : fait (document Claude Docs)
