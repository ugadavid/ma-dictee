# Ma Dictée alpha-0.1.3.5 · Windows x64

## Essai quotidien

Ouvre **Ma Dictée · ZI**, choisis **Au curseur** et détache la Capsule. Dans un brouillon vide, clique et dicte librement. En Bascule, un clic sur le micro démarre, un autre termine. En Maintenir, garde le bouton enfoncé puis relâche-le. Le Mini peut s’ouvrir pendant la prise. Garde le champ actif jusqu’au verdict.

**Le collage remplace le contenu du presse-papiers et y laisse le texte copié**, avec les espaces de raccord éventuels. Le système peut conserver cette copie selon ses réglages d’historique et de synchronisation. Ne dicte pas de données confidentielles dans un champ externe. Ma Dictée ne valide ni n’envoie le message.

La destination **Ma Dictée** conserve la saisie dans Studio, le Mini ou la Capsule. Elle ne modifie pas le presse-papiers pendant la prise. Le bouton Copier reste disponible. Les moteurs, les alias, le direct, les commandes internes et l’historique gardent leur fonctionnement habituel.

## Première ouverture

Chrome est présélectionné pour la voix, Ma Dictée pour le texte. Le micro est coupé. Chrome Web Speech peut transmettre la voix à un service distant. Il peut demander Internet et une autorisation du micro dans le compagnon de reconnaissance. Celui-ci se réduit quand il est prêt. Pour rester en local, choisir Whisper. Ses modèles sont fournis avec l’installateur. Si Chrome est absent, l’application propose Whisper. Aucun changement de moteur automatique.

Le choix du moteur et de la destination est mémorisé. Le champ et le raccourci global ne sont pas repris à la relance. Le raccourci Ctrl+Alt+F8, Ctrl+Alt+F9 ou Ctrl+Alt+F10 se règle pour la session. En mode externe, Espace reste au champ actif.

## Vérifier le résultat

- **Inséré** confirme la relecture du fragment, de la position et du voisinage accessibles.
- **Collage demandé · à vérifier** indique que la demande a été transmise sans preuve suffisante. Relis le brouillon avant toute action.
- En cas d’écart, de changement de champ ou de copie concurrente, vérifie le texte déjà présent avant **Copier la prise**. Cette copie volontaire porte sur la prise entière. Aucun second collage automatique. Si la sauvegarde échoue, copie la prise ou réessaie la sauvegarde avant de quitter.

Dans Studio, Ctrl+D, ou la poignée du flottant, ouvre le [diagnostic](../docs/diagnostic.md). « Quelque chose n’a pas fonctionné » regroupe deux minutes de contexte technique. Journaux de la version installée sous `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Les données restent dans `%LOCALAPPDATA%\MaDictee\Windows-035`. Désinstaller ne supprime pas ce profil.

## Aide locale

F1 ou le bouton ? ouvre Présentation. La touche ? est également disponible hors saisie. Dans l’aide, utilise les touches 1 à 4 ou les flèches sur les onglets, puis Tab pour lire la suite. Échap te rend la main. Raccourcis indique la combinaison externe enregistrée pour la session. Version indique le mode, la date UTC et les douze premiers caractères du commit de livraison. Outils présente les composants et les licences locales, sans démarrage du micro.

## Fabrication privée

Sur Windows x64, utiliser PowerShell 7, le SDK .NET 10 et Inno Setup 7. Depuis une copie neuve, la compilation ordinaire utilise `dotnet build app/MaDictee.csproj -c Release`. Pour éviter de remplacer une sortie utilisée par un ancien lanceur, ajouter `--artifacts-path obj/dev`. Une sortie ordinaire requiert les runtimes .NET Desktop et ASP.NET Core 10, WebView2 et les modèles préparés dans le dossier `models` voisin de l’exécutable.

```powershell
./installer/Construire.ps1 -Build obj/MD003f
```

Travaille sur un commit propre. Le canal et la version Windows à quatre groupes viennent de MaDictee.csproj. L’identité MaDictee-ZI reste stable. Seuls MaDictee.exe et MaDictee.dll dérogent à la comparaison numérique pour passer de 0.3.5.0 à 0.1.3.5. Ferme l’application avant de lancer le Setup. Le dossier remise contient les quatre fichiers privés, dont la [notice](../installer/Notice.txt) et le manifeste. Vérifie les empreintes avant installation, puis compare F1 et 3 au manifeste.

Le [script](../installer/Construire.ps1) génère le Setup privé dans ce dossier. Le paquet contient les runtimes .NET x64, Whisper et ses deux modèles contrôlés par empreinte. Les composants Microsoft sont vérifiés par signature lors de la fabrication. L’installation par utilisateur vérifie Visual C++ x64 et WebView2. En leur absence, Visual C++ peut demander une élévation et l’amorceur WebView2 nécessite Internet. Aucun binaire à publier sur GitHub.

## Banc autonome

Bureau de test libre, Google Chrome, Bloc-notes et une voix Windows française. Le banc remplace réellement le presse-papiers, manipule uniquement ses témoins et ne demande aucune préparation du navigateur personnel. Le test Chrome Web Speech transmet uniquement le WAV synthétique au service de reconnaissance. Rejouer chaque scène séparément et lire son code de sortie.

```powershell
dotnet build tests/Clavier.csproj -c Release --artifacts-path obj/atelier/run
./app/Prepare-Models.ps1 -Destination obj/atelier/models
powershell.exe -NoProfile -File tests/Voix.ps1 -Destination obj/atelier/samples
Push-Location obj/atelier/run
try {
    foreach ($scene in 'help','startup','browser','rich','fault','note','whisper','chrome') {
        & ./bin/Clavier/release/Clavier.exe --scene $scene
        if ($LASTEXITCODE) { throw $scene }
    }
    & ./bin/Clavier/release/Clavier.exe --restart
} finally { Pop-Location }
```

Les résultats restent sous le répertoire de travail du banc. Les témoignages de frappe suivante et d’annulation appartiennent aux tests. Pour les contrôles de régression, compiler `tests/Recette.csproj` dans une arborescence distincte et exécuter `--checks`, `--units`, `--take-edges`, `--md001a` et `--md001c`. Après recette, préserver les journaux utiles et les preuves, puis fermer ses seuls témoins et retirer les sorties de développement identifiées.
