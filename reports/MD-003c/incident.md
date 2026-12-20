# Le lot est accepté, le texte est faux

[Rapport comparatif](../MD-003c.md) · [Banc de recette](../../tests/ClavierScene.cs)

![Contrôle avant copie sur le Bloc-notes](whisper.png)

## Ce que l’on peut reproduire

Dans le Bloc-notes de test, sélection inversée du nom de la ville dans la phrase du train. Le banc alimente le moteur local avec un WAV français synthétique. Le modèle a bien produit la phrase complète prévue par la fixture. La sauvegarde a été relue et le lot présenté à Windows en une seule fois. **Les 100 événements ont été acceptés.** Le contrôle indépendant du texte entier par le banc a trouvé la fin du fragment absente. La lecture de proximité du produit a détecté l’écart. Le presse-papiers n’a pas changé et l’annulation native du banc a rendu le document initial.

Cet échec est intermittent. Pour un contrôle déterministe, exécuter le scénario `board` indiqué dans le rapport. Le champ fictif `ignored` absorbe les caractères. Le champ `rewrite` remet son contenu initial après 180 ms. La seconde lecture détecte aussi cette dernière panne. Vérifier la copie proposée, l’archive unique, le champ voisin et l’absence de seconde demande de frappe.

## Trace expurgée

Une seule opération, vue Capsule flottante. Durées en millisecondes depuis la demande. Aucune valeur de champ, donnée de navigation, frappe de l’utilisateur, adresse, identité ou chemin dans cet extrait.

| ms | Étape | Observation |
|---:|---|---|
| 0 | request · gesture · trigger | requested · switch · button |
| 0 | engine · destination · method | whisper · external · unicode |
| 42 | target | verified |
| 111 | capture | ready |
| 465 puis 869 | move | mini puis slim |
| 1 647 | stop | pending |
| 1 648 | stop | verified |
| 2 367 | final | ready |
| 2 369 | decision | dictation |
| 2 370 | archive | verified |
| 2 405 | stability | verified |
| 2 482 | dispatch | accepted_100_of_100 |
| 3 651 | readback | mismatch · inconsistent |
| 3 654 | finish | mismatch · inconsistent |

Le nombre d’événements ne permet pas de localiser la cause dans Windows, dans le contrôle ou ailleurs dans la chaîne. **Ne pas répéter automatiquement.** Le résultat doit d’abord être examiné dans le document. Une copie volontaire reste disponible. My Tickets est déconnecté.
