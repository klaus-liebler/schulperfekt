import { defineConfig } from "vite";
import path from "node:path";
import fs from "node:fs";

// Baut Leinwand und Handy-Ansicht von Podium nach src/SchulPerfekt.Web/wwwroot/podium (ausgeliefert unter /podium/).
// Im Dev-Server (npm run dev) gehen /podium/api und /podium/hub an das laufende SchulPerfekt.
// 3D-Modelle und Musik liegen nur einmal im Repository: direkt in wwwroot/podium (models/, music/). Gebaut werden nur index.html und assets/.
const AUSGABE = path.join(import.meta.dirname, "..", "..", "src", "SchulPerfekt.Web", "wwwroot", "podium");
fs.rmSync(path.join(AUSGABE, "assets"), { recursive: true, force: true });

const BACKEND = process.env.SCHULPERFEKT_BACKEND ?? "http://localhost:5300";

export default defineConfig({
	base: "./",
	publicDir: false,
	build: {
		target: "esnext",
		outDir: AUSGABE,
		emptyOutDir: false,
		chunkSizeWarningLimit: 1200,
	},
	server: {
		port: 5174,
		proxy: {
			"/podium/api": { target: BACKEND, changeOrigin: true },
			"/podium/hub": { target: BACKEND, changeOrigin: true, ws: true },
		},
	},
});
