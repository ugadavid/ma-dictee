# Le contrôle accepte la demande et ne change rien

[Retour au rapport](../MD-003.md) · [Injection et contrôles](../../tests/Witness.cs)

Une fenêtre WinForms jetable affiche deux noms de ville. Le nom attendu figure déjà ailleurs. Le banc sélectionne le second, puis son contrôle renvoie un succès au message de remplacement sans toucher au document. Le décodeur est contrôlé. La fenêtre, la sélection, la boucle Windows et les lectures sont réelles.

## Trace expurgée

Une seule opération, identifiant remplacé par A, en Capsule flottante. Durées cumulées en millisecondes. Sélection de faits du journal de la compilation Release, sans donnée de document.

| Prise | ms | Étape | Observation |
|---|---:|---|---|
| A | 0 | request | requested |
| A | 1 | gesture | switch |
| A | 2 | target | edit |
| A | 3 | target | verified |
| A | 9 | engine | whisper |
| A | 9 | destination | external |
| A | 14 | capture | ready |
| A | 174 | stop | verified |
| A | 462 | final | ready |
| A | 465 | archive | verified |
| A | 468 | method | replace_selection |
| A | 469 | dispatch | accepted |
| A | 578 | readback | mismatch |
| A | 581 | finish | mismatch |

La cause de l’écart observé est codée `unexpected_effect`. Le test sait pourquoi le champ n’a pas changé. Le logiciel n’attribue aucune cause interne à l’application tierce. Le message « Insertion incorrecte » reste accessible. Le document entier et son témoin ont gardé leur valeur initiale. La prise a une seule entrée dans l’historique.

![Écart détecté dans le flottant](ecart.png)

## Contre-épreuves

| Injection dans le contrôle de test | Relecture | Contrôle indépendant |
|---|---|---|
| Substitution de huit caractères par huit autres | mismatch à 572 ms | Le mot incorrect reste visible. Aucun second remplacement. |
| Relecture rendue impossible après intervention | unknown à 561 ms | Le document entier lu par le banc contient une seule insertion. |
| Traitement retardé de 400 ms | unknown à 639 ms | Après le délai, une seule insertion. |
| Changement de fenêtre puis retour, modification de sélection, saisie ou fermeture | lost | Aucune livraison différée au prochain champ. |
| Échec d’archive provoqué avant l’action | archive failed | Aucun message de remplacement. Réessayer sauvegarde la même prise. |

![Panne de sauvegarde avant envoi](secours.png)

Les neuf prises sont revenues dans le même profil après relance. Micro arrêté, raccourci désactivé et mode interne. Aucun marqueur des champs, de la transcription, du brouillon ou des témoins du presse-papiers dans le journal contrôlé. Aucun journal brut dans le dépôt.
