# Werkzeugseiten (gehostete Unterrichtswerkzeuge)

Quelle für die Seiten unter `src/SchulPerfekt.Web/wwwroot/werkzeuge/` (FA-1427 ff.):

| Werkzeug | Quelle | Lizenz | Hinweis |
| --- | --- | --- | --- |
| Zeichenfläche | `excalidraw/` mit `@excalidraw/excalidraw` (React) | MIT | Schriften lokal (ohne die 13 MB CJK-Schrift Xiaolai), keine Anfragen an Dritte |
| H5P-Abspieler | `h5p-standalone` (Paket `dist/`) | MIT | Inhalte kommen aus dem hochgeladenen .h5p-Paket der Lehrkraft |
| GeoGebra | `wwwroot/werkzeuge/geogebra.html` lädt das Bundle der Schule | GeoGebra-Lizenz (nicht kommerziell frei, „Made with GeoGebra®“) ⚑ | Bundle nicht im Repository; Ordner über `Werkzeuge:GeoGebraOrdner` |

Bauen: `npm ci && npm run build` (Vite baut Excalidraw, `kopieren.mjs` kopiert Schriften und H5P-Abspieler). Das Ergebnis ist eingecheckt,
damit `dotnet build` ohne Node auskommt. `overrides` in `package.json` heben Unterpakete mit bekannten Lücken an (`npm audit`: 0 Funde).
