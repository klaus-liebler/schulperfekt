// Excalidraw in SchulPerfekt (FA-1427 ff.): Zeichnung eines Einsatzes öffnen, beim Kind speichern (Datei in „Meine Dateien/Werkzeuge“).
import React, { useEffect, useRef, useState } from "react";
import { createRoot } from "react-dom/client";
import { Excalidraw, serializeAsJSON } from "@excalidraw/excalidraw";
import "@excalidraw/excalidraw/index.css";

const id = new URLSearchParams(location.search).get("id");
const api = p => `/api/werkzeug/${id}${p}`;

async function laden() {
	const s = await fetch(api(""));
	if (s.status === 401) { location.href = "/anmelden?ReturnUrl=" + encodeURIComponent(location.pathname + location.search); return null; }
	if (!s.ok) throw new Error((await s.json().catch(() => ({}))).fehler ?? "Nicht verfügbar");
	const start = await s.json();
	for (const quelle of start.hatStand ? ["/stand", "/vorlage"] : ["/vorlage"]) {
		const r = await fetch(api(quelle));
		if (r.status === 200) {
			try { return { start, daten: JSON.parse(await r.text()) }; } catch { /* keine Zeichnung */ }
		}
	}
	return { start, daten: null };
}

function App() {
	const [stand, setStand] = useState(null);
	const [fehler, setFehler] = useState("");
	const [meldung, setMeldung] = useState("");
	const zeichnung = useRef(null);
	const geaendert = useRef(false);

	useEffect(() => { laden().then(setStand).catch(e => setFehler(e.message)); }, []);

	async function speichern() {
		const a = zeichnung.current;
		if (!a) return;
		const json = serializeAsJSON(a.getSceneElements(), a.getAppState(), a.getFiles(), "local");
		const r = await fetch(api("/stand"), { method: "POST", headers: { "Content-Type": "application/json" }, body: json });
		if (r.ok) { geaendert.current = false; setMeldung("Gespeichert " + new Date().toLocaleTimeString("de-DE", { hour: "2-digit", minute: "2-digit" })); }
		else setMeldung((await r.json().catch(() => ({}))).fehler ?? "Speichern fehlgeschlagen");
	}

	useEffect(() => {
		const t = setInterval(() => { if (geaendert.current) void speichern(); }, 60000);
		return () => clearInterval(t);
	}, []);

	if (fehler) return <main className="wz-fehler"><h1>Zeichenfläche</h1><p>{fehler}</p></main>;
	if (!stand) return <main className="wz-fehler"><p>Wird geladen …</p></main>;
	return (
		<div className="wz-seite">
			<header className="wz-kopf">
				<div><h1>{stand.start.titel}</h1>{stand.start.auftrag && <p>{stand.start.auftrag}</p>}</div>
				<span className="wz-leise">{meldung}</span>
				<button onClick={speichern}>Speichern</button>
			</header>
			<div className="wz-flaeche">
				<Excalidraw langCode="de-DE" excalidrawAPI={a => (zeichnung.current = a)} onChange={() => (geaendert.current = true)}
					initialData={stand.daten ? { elements: stand.daten.elements, appState: { ...stand.daten.appState, collaborators: new Map() }, files: stand.daten.files } : null} />
			</div>
		</div>
	);
}

createRoot(document.getElementById("wurzel")).render(<App />);
