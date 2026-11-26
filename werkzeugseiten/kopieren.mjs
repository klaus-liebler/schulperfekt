// Kopiert nach dem Build die Laufzeitdateien, die nicht gebündelt werden: Excalidraw-Schriften (ohne die 13 MB CJK-Schrift Xiaolai)
// und den H5P-Abspieler (h5p-standalone, MIT).
import { cpSync, readdirSync } from "node:fs";
import path from "node:path";

const wurzel = import.meta.dirname;
const ziel = path.join(wurzel, "..", "src", "SchulPerfekt.Web", "wwwroot", "werkzeuge");
const schriften = path.join(wurzel, "node_modules", "@excalidraw", "excalidraw", "dist", "prod", "fonts");
for (const f of readdirSync(schriften).filter(f => f !== "Xiaolai")) {
	cpSync(path.join(schriften, f), path.join(ziel, "excalidraw", "fonts", f), { recursive: true });
}
cpSync(path.join(wurzel, "node_modules", "h5p-standalone", "dist"), path.join(ziel, "h5p"), { recursive: true });
console.log("Schriften und H5P-Abspieler kopiert");
