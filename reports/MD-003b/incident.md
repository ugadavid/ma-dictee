# Déclaration acceptée puis démentie par la relecture

Une clé jetable du compte courant, hors des hôtes de Chrome, reçoit le manifeste du banc. Entre la publication et la vérification, le banc remplace la référence par une valeur étrangère. La relecture échoue et le retrait respecte la valeur inconnue. Le banc nettoie ensuite sa seule clé de test.

| Opération anonymisée | Étape | Observation | Cause | Temps cumulé |
|---|---|---|---|---:|
| A · registration | request | requested | none | 1 ms |
| A · registration | finish | mismatch | registration_readback | 12 ms |
| B · take | verify | verified | none | 631 ms |
| B · take | archive | verified | none | 631 ms |
| B · take | protect | verified | none | 633 ms |
| B · take | finish | inserted | none | 633 ms |
| C · registration | finish | kept | withdraw_unconfirmed | 0 ms |

**Message relu dans l’interface** — « Déclaration Windows non confirmée à la relecture · Extension ChatGPT sans réponse · aucun envoi du message ».

![Diagnostic du banc sur une déclaration incohérente](panne.png)

Le témoin B utilise une source fictive et le document interne. La page du diagnostic est capturée après vérification du document. La panne du transport n’a déclenché ni lancement de Chrome ni perte du texte interne. Les durées concernent cette exécution de développement. [Test de propriété](../../tests/Registration.cs) · [Injection et contrôle de l’affichage](../../tests/NativeScene.cs) · [Rapport](../MD-003b.md).
