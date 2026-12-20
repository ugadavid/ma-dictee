# MD-002a · Interruption avant le résultat final

[Rapport](../MD-002a.md) · [Test reproductible](../../tests/Bridge.cs) · [Diagnostic](../../docs/diagnostic.md)

**Déclenchement.** La phase `interruptions` de `Recette.exe --md002a` simule une panne réseau après une hypothèse ressemblant à une commande d’effacement. Le client de test est appairé au vrai serveur local. Les événements de reconnaissance sont contrôlés, sans micro ni panne imposée à Windows.

**Résultat.** Le texte précédent reste identique, la récupération est proposée et aucune suppression ne se produit. Le lecteur de traces a trouvé une seule fin pour cet UUID. Les contrôles de confidentialité sur le dossier de test et l’aperçu figé ont réussi.

![Proposition de copie sans exécution](reseau.png)

## Extrait expurgé

Une prise dans Studio, durées cumulées issues du journal du profil jetable. Les identifiants, dates et champs communs sont omis. Les deux colonnes de codes suivent l’ordre des événements de cette prise. Les temps caractérisent le banc déterministe.

| ms | Étape | Observation |
|---:|---|---|
| 0 | request | requested |
| 0 | engine | chrome |
| 0 | link | ready |
| 0 | open | pending |
| 1 | permission | granted |
| 1 | used | chrome |
| 1 | service | ready |
| 1 | capture | ready |
| 32 | interim | ready |
| 33 | release | verified |
| 33 | finish | failed |

Cause `network`, dernière étape attestée `release`. Aucune décision métier, aucune archive.

Une autre épreuve omet le rappel final alors que la piste est libérée. Au bout de 6,5 s plus la cadence du contrôle, la liaison est invalidée et l’utilisateur peut choisir Whisper. Une rupture sans attestation de libération conduit à un état différent. Toute nouvelle prise est bloquée jusqu’à la fermeture du compagnon et la relance de l’application.
