# Deux réussites apparentes dans le composeur

Sur le [formulaire fictif](../../tests/composer.html), le [pilote](../../tests/Atelier.cjs) prépare une sélection identique avant chaque essai. Le décodeur est contrôlé. Dans le cas A, l’API d’édition renvoie vrai sans modifier le champ. Dans le cas B, l’éditeur accepte la modification puis revient au brouillon initial après 170 ms. Une vérification au seul premier rendu aurait accepté B.

## Trace expurgée

Les colonnes A et B remplacent deux identifiants éphémères distincts. Temps cumulés en millisecondes depuis la demande. Seules les étapes utiles de chaque opération ont été retenues.

| Étape | Observation | A | B |
|---|---|---:|---:|
| request | requested | 0 | 0 |
| gesture | switch | 1 | 1 |
| target | chat | 1 | 1 |
| target | verified | 4 | 4 |
| stop | pending | 27 | 26 |
| archive | verified | 48 | 44 |
| method | composer | 50 | 47 |
| readback | mismatch | 421 | 418 |
| finish | mismatch | 426 | 420 |

La dernière garantie avant l’action est la relecture de l’archive. La cause enregistrée pour les deux écarts est `unexpected_effect`. Le diagnostic ne déduit pas la nature du défaut de la page. Les deux causes précises sont connues grâce aux injections du banc.

![Le flottant demande une vérification avant copie](chat-rollback.png)

À la fin de chaque essai, le brouillon initial et l’autre onglet sont intacts. Le témoin de soumission reste à zéro. Une seule nouvelle ligne est conservée dans l’historique, sans écriture sur la feuille interne. Aucun second essai automatique. Les prises restent présentes après relance. En cas d’effet inconnu, comparer d’abord le champ à la prise, puis copier volontairement si nécessaire.

Rejouer `node ../../../tests/Atelier.cjs` depuis le dossier de compilation préparé selon le [guide](../../app/Moteurs.md). [Retour au rapport](../MD-003a.md).
