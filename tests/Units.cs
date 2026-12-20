using System.Text.Json;

internal static partial class Program
{
    static async Task Units(){
        foreach(var (input,expected) in new[]{
            ("Le billet coûte 12,50 €|","Le billet coûte|"),("Total 1 234,56 €.|","Total|"),
            ("Total 1\u00a0234,56\u00a0€|","Total|"),("Le billet coûte 12,50 euros|","Le billet coûte|"),
            ("Valeur 3,14|","Valeur|"),("Départ à 17:32.|","Départ à|"),("Départ à 17 h 32|","Départ à|"),
            ("Le 20/12/2026|","Le|"),("Le 20-12-2026|","Le|"),("Coucou mon GPTouille<3|","Coucou mon GPTouille|"),
            ("Voilà l’après-midi.|","Voilà|"),("Le billet coûte 12,50 € demain|","Le billet coûte 12,50 €|"),
            ("Prix 12,50 €| demain","Prix| demain"),("Prix 12,50 € |demain","Prix |demain"),
            ("Lyon\nTotal 17 h 32|\nParis","Lyon\nTotal|\nParis"),("Lyon\n12,50 €|  \nParis","Lyon\n|\nParis"),
            ("Lyon\n|Paris","Lyon\n|Paris"),("Un 12,|50 €","Un 12,|50 €"),("Le 20/12|/2026","Le 20/12|/2026"),
            ("Le prix est 12€50|","Le prix est|"),("RDV 17:32:10|","RDV|"),
            ("Le 20.12.2026|","Le|"),("Ma version 0.3.0|","Ma version|"),("Il est 17 h 5|","Il est|"),
            ("Prix 12€50.| demain","Prix| demain"),("RDV 17:32:10,| ici","RDV| ici"),
            ("Le 20.12.2026.|","Le|"),("Version 0.3.0…| stable","Version| stable"),
            ("Un\nIl est 17 h 5.| \nDeux","Un\nIl est|\nDeux"),
            ("Prix 12€|50.","Prix 12€|50."),("RDV 17:32|:10","RDV 17:32|:10"),
            ("Le 20.12.|2026","Le 20.12.|2026"),("Version 0.3|.0","Version 0.3|.0"),
            ("Il est 17 h| 5","Il est 17 h| 5"),("Un 2. 3.14.|","Un 2.|"),
            ("Le prix est 12€50 demain|","Le prix est 12€50|")
        }){
            await Task.Delay(160);
            var v=JsonSerializer.Serialize(input.Replace("|",""));
            var w=JsonSerializer.Serialize(expected.Replace("|",""));
            int a=input.IndexOf('|'),b=expected.IndexOf('|');
            await Check("Initial",$"seed({v},{a});return both({v})");
            await Dictate("Stop, efface le dernier mot");
            await Check(input+" → "+expected,$"return both({w})&&editor.selectionStart==={b}&&editor.selectionEnd==={b}&&!listItems(takePrefix).length&&listItems(draftPrefix)[0].text==={w}");
            if(input!=expected)await Check("Annulation et curseur",$"byId('undo').click();return both({v})&&editor.selectionEnd==={a}");
        }
        await Check("Sélection","seed('Un prix',3,7);return true");
        await Dictate("Stop, efface le dernier mot");
        await Check("Refus et tolérance","return both('Un prix')&&voiceOrder('Stop, et face mot')==='mot'&&!voiceOrder('Top efface mot')&&!voiceOrder('la voiture a marqué un stop')");
        await Check("Brouillon","seed('Coucou mon GPTouille<3');return true");
        await Dictate("Stop, et face mot");
        await Check("Reprise","byId('resumeLast').click();return both('Coucou mon GPTouille')&&!listItems(takePrefix).length");
    }
}
