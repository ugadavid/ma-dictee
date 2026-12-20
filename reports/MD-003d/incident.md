# MD-003d · Un lot accepté ne prouve pas l’écriture

## Témoin 0.3.3, Bloc-notes réel

Sélection inversée dans le document fictif. La chaîne fixe de 50 unités est correcte à l’entrée du clavier. Windows accepte les 100 événements. Le document complet diffère aux indices 18 à 76. [Ligne montagnes](lot-notes.csv). La première modification est observée à 67 ms, la dernière à 713 ms et le résultat métier reste faux après le verdict. Aucun moteur de reconnaissance ne participe à cet essai.

Extrait expurgé d’une même opération. Les temps sont relatifs à la demande technique, avant la photographie de la cible. Les CSV démarrent plus tard, à la remise du fragment.

| ms | Étape | Observation | Cause |
|---:|---|---|---|
| 0 | request | requested | — |
| 11 | target | verified | — |
| 23 | stability | verified | — |
| 77 | dispatch | accepted_100_of_100 | — |
| 916 | readback | mismatch | inconsistent |
| 917 | finish | mismatch | inconsistent |

Un silence de l’API Windows peut donc cacher une altération. Sur la série livrée, la même phrase fixe dans le Bloc-notes a donné dix documents complets exacts, curseur et frappe suivante compris. [Détail](final-notes.csv).

## Réécriture différée sur la version livrée

Le formulaire jetable rétablit silencieusement le document initial environ 180 ms après la dernière modification. Le contrôle final constate la réécriture. La prise demeure dans l’historique, le voisin est intact et il n’y a aucun nouvel envoi. Le retour « Résultat différent » constitue ici une réussite de détection et un échec d’insertion.

![Alerte avec copie volontaire](rewrite.png)

Extrait chronologique d’une prise fictive de la scène `board`, sans identifiants. Le décodeur de test fournit un texte fixe par la voie locale.

| ms | Étape | Observation |
|---:|---|---|
| 0 | request, gesture, trigger | requested, switch, button |
| 0 | engine, destination, method, strategy | whisper, external, unicode, grapheme |
| 17 | target | verified |
| 19 | capture | ready |
| 764 | stop, final | verified, ready |
| 793 | decision | dictation |
| 794 | archive | verified |
| 814 | stability | verified |
| 1 403 | stability | rewritten |
| 1 403 | dispatch, progress | accepted_16_of_16, units_8_of_8 |
| 1 403 | readback | mismatch, inconsistent |
| 1 404 | finish | mismatch, inconsistent |

Le bilan des envois est journalisé en fin de boucle. Son horodatage ne correspond pas au premier événement. L’autre panne injectée accepte les événements du premier graphème mais ignore la modification. Le clavier coupe la suite et [propose la copie](ignored.png).

## Rupture spontanée de la série WinForms

Sur le troisième long, le contrôle du premier plan est perdu à 19 370 ms. Le bilan à 19 387 ms indique `accepted_1416_of_1416`, `units_708_of_935`, puis `readback/partial`. Une seule fin à 19 388 ms. Le banc refuse d’aller lire le champ après ce changement. 708 est le nombre d’unités demandées dans des lots acceptés, sans garantie du texte réellement présent. Cette tentative interrompue figure séparément des lignes complètes du [CSV](final-formulaire.csv). La série suivante démarre sur une fenêtre jetable neuve.
