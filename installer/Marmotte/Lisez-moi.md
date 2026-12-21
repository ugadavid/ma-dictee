# Ma Dictée · La marmotte au casque violet

**Choix de David · 21 décembre 2026** · [Intégration MD-003f](../../missions/MD-003f.md)

![Accueil, en-tête, icônes et Studio](MaDictee-Apercu.png)

Les deux illustrations originales ont été créées pour Ma Dictée. Le portrait sur fond transparent et la scène alpine sont indépendants. Les planches sont des maquettes. Les captures après compilation feront foi pour le rendu Windows.

- **Sources** conserve le portrait PNG transparent de 512 × 512 et la scène verticale de 508 × 1 024. Ne pas trop serrer le casque ni couper le micro. La variante HD du volet est un agrandissement de la scène.
- **Windows** fournit le [fichier ICO](Windows/MaDictee.ico) en 16, 20, 24, 32, 40, 48, 64, 96, 128 et 256 px et dix PNG. Employer le PNG 96 px pour un emplacement de 32 px CSS. Garder les proportions et la transparence.
- **Assistant** contient les séries Alpes et Marmotte aux échelles de référence de Téléporte-moi, 100, 125, 150, 175, 200, 250 et HD. À 100 %, le volet fait 202 × 386 et l’en-tête 58 × 58. Vérifier la sélection et la mise à l’échelle dans le vrai Setup.
- [Empreintes des 29 ressources](SHA256SUMS.txt) pour contrôler les copies avant intégration.

Dans la section existante de `installer/MaDictee.iss`, conserver le style moderne et utiliser les chemins relatifs suivants.

```ini
SetupIconFile=Marmotte\Windows\MaDictee.ico
DisableWelcomePage=no
DisableFinishedPage=no
WizardImageFile=Marmotte\Assistant\Alpes-*.png
WizardSmallImageFile=Marmotte\Assistant\Marmotte-*.png
```

## Les quatre rubriques de l’aide

![Aide Minuit, quatre vues](MaDictee-Aide.png)

Les extraits montrent les proportions, le ton et la navigation. La date de construction, la révision, le mode et les versions sont lus à l’exécution. Conserver l’accès au diagnostic et les explications utiles de l’aide actuelle.
