# Privacybeleid

Ingangsdatum · 2026-12-25

**Microsoft Store-versie en draagbare versie voor Windows**

Je kunt u8Edit zonder account gebruiken. De editor bevat geen advertenties of ingebouwde analysetools en stuurt geen documenten, voorkeuren of recente bestandspaden naar de uitgever.

## Je bestanden

De editor leest de documenten die je opent, bestanden in mappen die je bekijkt of doorzoekt en lokale afbeeldingen in het Markdown-voorbeeld. Tekst vergelijken, omzetten en versleutelen gebeurt op je computer.

Met ‘Edit with u8Edit’ geeft Windows Verkenner de geselecteerde paden door aan de editor op je computer. Je kiest zelf waar je bestanden opslaat. Bij het opslaan kan er naast het doelbestand een tijdelijk bestand ontstaan. Voor netwerkschijven en gesynchroniseerde mappen gelden de instellingen van de server of synchronisatiedienst. Andere apps, de klembordgeschiedenis of synchronisatie kunnen toegang hebben tot gegevens die je naar het Windows-klembord kopieert.

Voor het weergeven en exporteren van Markdown gebruikt de editor Microsoft Edge WebView2 met een tijdelijk privéprofiel. Het voorbeeld blokkeert externe bronnen. Wanneer de weergave-engine wordt afgesloten, probeert de editor het profiel te verwijderen. Geëxporteerde bestanden kunnen lokale afbeeldingen bevatten. Bij versleuteling blijven eerdere kopieën in de bewerkingsgeschiedenis, op het klembord of in back-ups bestaan.

## Voorkeuren en recente bestanden

In je Windows-profiel bewaart de editor lettertype, thema en tabbreedte en maximaal 20 recente bestandspaden. Die kunnen je gebruikersnaam bevatten. Windows beschermt het leesbare XML-bestand met account- en bestandsrechten.

- Draagbare versie · `%LOCALAPPDATA%\u8Edit\settings.xml` Deze versie kan instellingen uit een ouder configuratiebestand naast het uitvoerbare bestand importeren.

- Microsoft Store · `%LOCALAPPDATA%\Packages\<package-family>\LocalState\settings.xml`

De Store-versie kan de instellingen en de lijst met recente bestanden eenmalig uit de draagbare versie importeren. Daarna heeft elke versie haar eigen kopie. Ga in elke versie naar File → Recent files en kies Clear history om de lijst te wissen. Sluit de editor en verwijder het bijbehorende instellingenbestand om de voorkeuren terug te zetten. Je documenten blijven behouden.

## Andere diensten en contact

Windows, de Microsoft Store en WebView2 beheren hun eigen updates en diagnostische gegevens volgens je instellingen en de [privacyverklaring van Microsoft](https://privacy.microsoft.com/nl-nl/privacystatement). Links in Help → About openen je browser of e-mailapp.

Mail vragen of verzoeken naar [info@u8edit.com](mailto:info@u8edit.com). De ontvanger krijgt je e-mailadres en de gegevens die je meestuurt. Stuur geen gevoelige documentinhoud mee.
