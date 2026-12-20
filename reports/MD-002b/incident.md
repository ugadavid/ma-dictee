# MD-002b · Ce que Windows et le diagnostic ont confirmé

Les tableaux ne reprennent que les codes et durées utiles des essais de [Remote.cs](../../tests/Remote.cs). Les lettres A, B, C et D remplacent les identifiants de fenêtres. Les contrôles Windows sont distincts des captures WebView2.

## Réduction neutralisée et ambiguïté

Sur un bureau Win32 non affiché, le banc lance un Chrome témoin avec un profil vide. Il neutralise la commande de réduction dans le contrôleur de test. La fenêtre reste visible. La relecture de `IsIconic` empêche d’annoncer une réduction. Puis un deuxième profil affiche exactement le même titre que le premier. La recherche doit retourner zéro. Le contrôle vérifie que les deux fenêtres restent ouvertes et non réduites. La première conserve ses dimensions.

| Action | Étape | Observation | Cause |
|---|---|---|---|
| Compagnon témoin | request | requested | none |
| Réduction sans effet | window | manual | none |
| Fin de cette opération | finish | mismatch | window_unverified |
| Rappel avec deux candidats | request | requested | none |
| Identification | window | manual | none |
| Fin de cette opération | finish | mismatch | window_unverified |

Le [contrôleur](../../app/CompanionWindow.cs) vérifie la classe de fenêtre, le chemin du navigateur, l’unicité du titre éphémère et la continuité de la fenêtre déjà reconnue. Il ne fait aucune recherche par le seul nom « Chrome ». Son identifiant public est indépendant de la clé de liaison. Si l’identité ou la réduction ne peut être confirmée, Ma Dictée invite à réduire le compagnon à la main.

## État Windows du compagnon réel

| Moment | Fenêtre | Réduite selon Windows | Contrôle |
|---|---|---|---|
| Prêt avec autorisation simulée | A | Oui | minimized → verified |
| Rappel dans les paramètres | A | Non | visible → verified, 320 × 180 |
| Retour après passage à Whisper | B | Oui | minimized → verified |
| Après la phrase et les quatre changements | B | Oui | Studio réduit, flottant visible et TopMost, autre Chrome intact |
| Relance autorisée | C | Oui | minimized → verified, aucune prise à l’ouverture |
| Relance sans autorisation | D | Non | visible → verified, 520 × 380 |

Les dimensions proviennent de `GetWindowRect` à 96 dpi. Les images du compagnon utilisent `PrintWindow` sur la fenêtre de test uniquement. La fenêtre réduite est attestée par l’API native et la trace. Aucune capture du bureau privé.

## De la demande à l’insertion

Une même opération de prise sur la fenêtre B. Temps cumulés en millisecondes depuis le début du diagnostic. Le chronomètre du test dans le [rapport](../MD-002b.md) inclut aussi l’envoi du geste et la lecture du DOM.

| ms | Étape | Observation |
|---:|---|---|
| 0 | request | requested |
| 1 | engine, link, open | chrome, ready, pending |
| 264 | permission, used | granted, chrome |
| 270 | service | ready |
| 277 | capture | ready |
| 961 | interim | ready |
| 1 312 | move | mini |
| 2 594 | move | slim |
| 3 437 | move | mini |
| 4 592 | move | slim |
| 7 695 | stop | pending |
| 7 697 | release | verified |
| 7 775 | stop, final | verified, ready |
| 7 776 | decision | dictation |
| 7 780 | verify | verified |
| 7 781 | archive | verified |
| 7 782 | protect, finish | verified, inserted |

Après relance, le banc a relu une seule archive et repris le texte exact. La prise de commande suivante contient `decision/command` à 4 728 ms, `verify/verified` à 4 732 ms puis `protect/verified` et `finish/applied` à 4 733 ms. Aucune deuxième entrée d’historique.

## Interruption réseau injectée

Le client déterministe de [Bridge.cs](../../tests/Bridge.cs) a envoyé une hypothèse de suppression puis une erreur réseau. Après `interim/ready` à 33 ms et `release/verified` à 34 ms, une seule fin `failed` à 34 ms, cause `network`. Dernière étape vérifiée, `release`. Aucune décision de commande, aucune insertion ni archive. Le texte initial est resté intact et la [copie explicite](reseau.png) est proposée. Les messages ne reproduisent aucun verbatim dans les journaux.
