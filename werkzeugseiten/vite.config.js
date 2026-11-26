import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import path from "node:path";

// Baut die Excalidraw-Seite nach src/SchulPerfekt.Web/wwwroot/werkzeuge/excalidraw (ausgeliefert unter /werkzeuge/excalidraw/).
export default defineConfig({
	root: path.join(import.meta.dirname, "excalidraw"),
	base: "./",
	plugins: [react()],
	define: { "process.env.IS_PREACT": JSON.stringify("false") },
	build: {
		outDir: path.join(import.meta.dirname, "..", "src", "SchulPerfekt.Web", "wwwroot", "werkzeuge", "excalidraw"),
		emptyOutDir: true,
		chunkSizeWarningLimit: 4000,
	},
});
