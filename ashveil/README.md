# ASHVEIL : Les Lames du Crépuscule

ARPG mobile 3D (paysage), style manga cel-shadé, combat hack'n'slash nerveux,
inspiré du *feeling* des MMORPG dark fantasy des années 2000. Univers 100 % original.

## Contenu

| Chemin | Rôle |
| --- | --- |
| `design/balance.py` | Modèle d'équilibrage : courbe d'XP, PV des monstres, simulation de l'amélioration +0→+15, tables de butin |
| `design/balance.json` | Chiffres générés par le modèle, source unique pour le GDD et le futur prototype |

Le Game Design Document (livrable 1) est un document Claude Docs ; ses chiffres viennent de `balance.json`.

## Régénérer les chiffres

```sh
python3 ashveil/design/balance.py
```

## Livrables

1. Game Design Document : fait (v0.1)
2. Architecture du projet : à venir
3. Vertical slice jouable (prototype web Three.js, puis Unity 6) : à venir
4. Roadmap jusqu'au lancement : à venir
