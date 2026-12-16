// =====================================================================
// Dashboard: carga las 10 APIs en paralelo, filtros avanzados, favoritos,
// descarga del formato común y Modo Mood (elemento sorpresa).
// =====================================================================
(function () {
    "use strict";

    const configEl = document.getElementById("dashboardConfig");
    if (!configEl) return;

    const config = JSON.parse(configEl.textContent);
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? "";
    const LIMIT = 12;

    const state = {
        sources: new Map(config.sources.map((s) => [s.id, s])), // metadatos (icono, nombre…)
        data: new Map(),          // sourceId → ExportSource devuelta por la API
        favorites: new Map(),     // "sourceId|itemId" → id del favorito
        cards: new Map(),         // caché de tarjetas para no recrear videos al filtrar
        view: "sources",
        mood: null,
        moodMix: null
    };

    const $ = (id) => document.getElementById(id);
    const READ_ONLY_MESSAGE = "Tu cuenta es de solo lectura. Un administrador debe darte el rol Editor para guardar.";
    const filters = {
        text: $("fText"), category: $("fCategory"), mediaType: $("fMediaType"),
        source: $("fSource"), from: $("fFrom"), to: $("fTo"), sort: $("fSort")
    };

    // ---------- HTTP ----------

    async function request(url, options = {}) {
        const headers = { "X-Requested-With": "fetch", ...(options.headers || {}) };
        if (options.method && options.method !== "GET") headers["RequestVerificationToken"] = token;

        const response = await fetch(url, { ...options, headers });
        if (response.status === 401) {
            window.location.href = config.loginUrl;
            throw new Error("Necesitas iniciar sesión.");
        }
        if (response.status === 403) {
            throw new Error(READ_ONLY_MESSAGE);
        }

        let body = null;
        try { body = await response.json(); } catch { /* respuesta sin JSON */ }
        if (!response.ok) throw new Error(body?.error || `Error ${response.status}`);
        return body;
    }

    function postJson(url, payload) {
        return request(url, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(payload) });
    }

    // ---------- Utilidades ----------

    function toast(message, isError = false) {
        const box = $("toast");
        box.textContent = message;
        box.classList.toggle("is-error", isError);
        box.hidden = false;
        clearTimeout(toast.timer);
        toast.timer = setTimeout(() => (box.hidden = true), 3500);
    }

    function nowIsoUtc() {
        return new Date().toISOString().replace(/\.\d{3}Z$/, "Z");
    }

    function downloadJson(fileName, object) {
        const blob = new Blob([JSON.stringify(object, null, 2)], { type: "application/json;charset=utf-8" });
        const link = document.createElement("a");
        link.href = URL.createObjectURL(blob);
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(link.href), 1000);
    }

    function stamp() {
        const d = new Date();
        const pad = (n) => String(n).padStart(2, "0");
        return `${d.getFullYear()}${pad(d.getMonth() + 1)}${pad(d.getDate())}-${pad(d.getHours())}${pad(d.getMinutes())}`;
    }

    function sourceMeta(source) {
        const meta = state.sources.get(source.id) || {};
        return { id: source.id, name: source.name, url: source.url, category: source.category, icon: meta.icon };
    }

    // ---------- Favoritos ----------

    async function loadFavoriteKeys() {
        if (!config.isSignedIn) return;
        try {
            const keys = await request(config.urls.keys);
            state.favorites = new Map(Object.entries(keys));
        } catch {
            // Si falla, simplemente no se marcan los corazones.
        }
    }

    function refreshFavoriteButtons(key) {
        const isFav = state.favorites.has(key);
        document.querySelectorAll(`[data-key="${CSS.escape(key)}"] .fav-btn`)
            .forEach((button) => MediaCard.setFavoriteState(button, isFav));
        // Las tarjetas en caché que están ocultas por un filtro no están en el DOM.
        const cached = state.cards.get(key)?.querySelector(".fav-btn");
        if (cached) MediaCard.setFavoriteState(cached, isFav);
    }

    async function toggleFavorite(button, item, source, mood) {
        if (!config.isSignedIn) {
            window.location.href = config.loginUrl;
            return;
        }
        if (!config.canModify) {
            toast(READ_ONLY_MESSAGE, true);
            return;
        }

        const key = `${source.id}|${item.id}`;
        button.disabled = true;
        try {
            if (state.favorites.has(key)) {
                const body = new URLSearchParams({ id: state.favorites.get(key) });
                await request(config.urls.remove, {
                    method: "POST",
                    headers: { "Content-Type": "application/x-www-form-urlencoded" },
                    body
                });
                state.favorites.delete(key);
                toast("Quitado de favoritos");
            } else {
                const saved = await postJson(config.urls.add, {
                    source: { id: source.id, name: source.name, url: source.url ?? null, category: source.category ?? null },
                    item,
                    mood: mood || null
                });
                state.favorites.set(key, saved.id);
                toast("Guardado en favoritos ⭐");
            }
            refreshFavoriteButtons(key);
        } catch (error) {
            toast(error.message, true);
        } finally {
            button.disabled = false;
        }
    }

    // ---------- Carga de fuentes ----------

    function container(sourceId) {
        return document.querySelector(`.source-container[data-source-id="${CSS.escape(sourceId)}"]`);
    }

    function setStatus(sourceId, type, message, retry) {
        const box = container(sourceId)?.querySelector("[data-status]");
        if (!box) return;
        box.className = `source-status ${type ? "is-" + type : ""}`;
        box.textContent = message || "";
        if (retry) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "btn btn-sm btn-link";
            button.textContent = "Reintentar";
            button.addEventListener("click", retry);
            box.appendChild(button);
        }
    }

    async function loadSource(sourceId, query = "") {
        setStatus(sourceId, "loading", "Cargando…");
        container(sourceId)?.classList.add("is-loading");
        try {
            const url = `${config.urls.source}?id=${encodeURIComponent(sourceId)}&q=${encodeURIComponent(query)}&limit=${LIMIT}`;
            const exportFile = await request(url);
            const source = exportFile.sources[0];
            state.data.set(sourceId, source);
            setStatus(sourceId, null, source.items.length ? "" : "La API no devolvió resultados para esa búsqueda.");
        } catch (error) {
            state.data.delete(sourceId);
            setStatus(sourceId, "error", error.message, () => loadSource(sourceId, query));
        } finally {
            container(sourceId)?.classList.remove("is-loading");
            render();
        }
    }

    function loadAll(query = "") {
        document.querySelectorAll("[data-source-search] input").forEach((input) => (input.value = query));
        return Promise.allSettled([...state.sources.keys()].map((id) => loadSource(id, query)));
    }

    // ---------- Filtros avanzados ----------

    function readFilters() {
        return {
            text: filters.text.value.trim().toLowerCase(),
            category: filters.category.value,
            mediaType: filters.mediaType.value,
            source: filters.source.value,
            from: filters.from.value ? new Date(filters.from.value + "T00:00:00") : null,
            // "hasta" incluye todo el día
            to: filters.to.value ? new Date(new Date(filters.to.value + "T00:00:00").getTime() + 86400000) : null,
            sort: filters.sort.value
        };
    }

    function matches(item, source, f) {
        if (f.source && source.id !== f.source) return false;
        if (f.mediaType && item.mediaType !== f.mediaType) return false;
        if (f.category && (item.category || source.category) !== f.category) return false;
        if (f.text) {
            const haystack = `${item.title} ${item.description || ""} ${source.name}`.toLowerCase();
            if (!haystack.includes(f.text)) return false;
        }
        if (f.from || f.to) {
            const created = new Date(item.createdAt);
            if (f.from && created < f.from) return false;
            if (f.to && created >= f.to) return false;
        }
        return true;
    }

    function sortEntries(entries, sort) {
        const by = {
            newest: (a, b) => new Date(b.item.createdAt) - new Date(a.item.createdAt),
            oldest: (a, b) => new Date(a.item.createdAt) - new Date(b.item.createdAt),
            title: (a, b) => (a.item.title || "").localeCompare(b.item.title || "", "es"),
            source: (a, b) => a.source.name.localeCompare(b.source.name, "es")
        }[sort];
        return by ? [...entries].sort(by) : entries;
    }

    function visibleEntries() {
        const f = readFilters();
        const entries = [];
        for (const source of state.data.values()) {
            for (const item of source.items) {
                if (matches(item, source, f)) entries.push({ item, source });
            }
        }
        return { entries: sortEntries(entries, f.sort), filters: f };
    }

    function card(item, source) {
        const key = `${source.id}|${item.id}`;
        let node = state.cards.get(key);
        if (!node) {
            node = MediaCard.create(item, sourceMeta(source), {
                isFavorite: state.favorites.has(key),
                onToggleFavorite: (button) => toggleFavorite(button, item, source)
            });
            state.cards.set(key, node);
        }
        return node;
    }

    function render() {
        const { entries, filters: f } = visibleEntries();
        const total = [...state.data.values()].reduce((sum, s) => sum + s.items.length, 0);
        $("filterCount").textContent = `Mostrando ${entries.length} de ${total} items`;

        if (state.view === "all") {
            const grid = $("allGrid");
            grid.replaceChildren(...entries.map((e) => card(e.item, e.source)));
            if (!entries.length) grid.appendChild(emptyMessage());
            return;
        }

        for (const sourceId of state.sources.keys()) {
            const section = container(sourceId);
            if (!section) continue;
            const grid = section.querySelector("[data-grid]");
            const own = entries.filter((e) => e.source.id === sourceId);
            const loaded = state.data.has(sourceId);

            grid.replaceChildren(...own.map((e) => card(e.item, e.source)));
            // Si los filtros dejan vacía una fuente que sí tiene datos, se colapsa.
            const filteredOut = loaded && own.length === 0 && state.data.get(sourceId).items.length > 0;
            section.classList.toggle("is-filtered-out", filteredOut || (f.source && f.source !== sourceId));
        }
    }

    function emptyMessage() {
        const p = document.createElement("p");
        p.className = "empty-inline";
        p.textContent = "Nada coincide con estos filtros.";
        return p;
    }

    function setView(view) {
        state.view = view;
        document.querySelectorAll("[data-view]").forEach((b) => b.classList.toggle("active", b.dataset.view === view));
        $("sourcesView").hidden = view !== "sources";
        $("allView").hidden = view !== "all";
        render();
    }

    // ---------- Download del formato común ----------

    function downloadView() {
        const { entries } = visibleEntries();
        if (!entries.length) {
            toast("No hay items visibles para descargar.", true);
            return;
        }
        const grouped = new Map();
        for (const { item, source } of entries) {
            if (!grouped.has(source.id))
                grouped.set(source.id, { id: source.id, name: source.name, url: source.url ?? null, category: source.category ?? null, items: [] });
            grouped.get(source.id).items.push(item);
        }
        downloadJson(`dashboard-${stamp()}.json`, {
            version: "1.0",
            exportedAt: nowIsoUtc(),
            exportedBy: "Media Hub - Grupo 7 - Universidad Fidelitas",
            sources: [...grouped.values()]
        });
    }

    // ---------- Modo Mood ----------

    function burst(emoji) {
        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
        const layer = document.createElement("div");
        layer.className = "emoji-burst";
        layer.setAttribute("aria-hidden", "true");
        for (let i = 0; i < 18; i++) {
            const span = document.createElement("span");
            span.textContent = emoji;
            span.style.left = `${Math.random() * 100}%`;
            span.style.animationDelay = `${Math.random() * 0.5}s`;
            span.style.fontSize = `${1.2 + Math.random() * 1.6}rem`;
            layer.appendChild(span);
        }
        document.body.appendChild(layer);
        setTimeout(() => layer.remove(), 2600);
    }

    async function loadMood(moodId) {
        const mood = config.moods.find((m) => m.id === moodId);
        if (!mood) return;

        state.mood = mood;
        const panel = $("moodPanel");
        panel.hidden = false;
        document.body.style.setProperty("--mood-color", mood.color);
        document.body.classList.add("mood-active");
        document.querySelectorAll(".mood-btn").forEach((b) => b.classList.toggle("is-active", b.dataset.mood === moodId));

        $("moodTitle").textContent = `${mood.emoji} Mix para cuando estás ${mood.name.toLowerCase()}`;
        $("moodTagline").textContent = mood.tagline;
        $("moodStatus").textContent = "Armando tu mix sorpresa con las 10 APIs…";
        $("moodGrid").replaceChildren();
        panel.classList.add("is-loading");
        burst(mood.emoji);

        try {
            const mix = await request(`${config.urls.mood}?id=${encodeURIComponent(moodId)}`);
            state.moodMix = mix;
            const cards = [];
            mix.export.sources.forEach((source, index) => {
                for (const item of source.items) {
                    cards.push(MediaCard.create(item, sourceMeta(source), {
                        featured: index === 0, // la primera tarjeta es la "sorpresa" destacada
                        moodLabel: `${mood.emoji} ${mood.name}`,
                        isFavorite: state.favorites.has(`${source.id}|${item.id}`),
                        onToggleFavorite: (button) => toggleFavorite(button, item, source, mood.id)
                    }));
                }
            });
            $("moodGrid").replaceChildren(...cards);
            $("moodStatus").textContent = mix.failedSources.length
                ? `${cards.length} sorpresas. No respondieron: ${mix.failedSources.join(", ")}.`
                : `${cards.length} sorpresas, una de cada API. ¿No te convence? Pide otro mix.`;
        } catch (error) {
            $("moodStatus").textContent = error.message;
        } finally {
            panel.classList.remove("is-loading");
        }
    }

    async function saveMix() {
        if (!state.moodMix) return;
        if (!config.isSignedIn) {
            window.location.href = config.loginUrl;
            return;
        }
        if (!config.canModify) {
            toast(READ_ONLY_MESSAGE, true);
            return;
        }
        try {
            const result = await postJson(config.urls.saveMix, { mood: state.mood.id, export: state.moodMix.export });
            await loadFavoriteKeys();
            state.moodMix.export.sources.forEach((s) => s.items.forEach((i) => refreshFavoriteButtons(`${s.id}|${i.id}`)));
            toast(`Mix guardado: ${result.added} nuevos, ${result.replaced} actualizados ⭐`);
        } catch (error) {
            toast(error.message, true);
        }
    }

    function closeMood() {
        $("moodPanel").hidden = true;
        document.body.classList.remove("mood-active");
        document.body.style.removeProperty("--mood-color");
        document.querySelectorAll(".mood-btn").forEach((b) => b.classList.remove("is-active"));
        state.mood = null;
        state.moodMix = null;
    }

    // ---------- Eventos ----------

    function bindEvents() {
        Object.values(filters).forEach((input) => {
            input.addEventListener("input", render);
            input.addEventListener("change", render);
        });

        $("clearFilters").addEventListener("click", () => {
            Object.values(filters).forEach((input) => (input.value = ""));
            render();
        });

        document.querySelectorAll("[data-view]").forEach((button) =>
            button.addEventListener("click", () => setView(button.dataset.view)));

        $("downloadView").addEventListener("click", downloadView);

        $("globalSearch").addEventListener("submit", (event) => {
            event.preventDefault();
            state.cards.clear();
            loadAll($("globalSearchInput").value.trim());
        });
        $("resetSearch").addEventListener("click", () => {
            $("globalSearchInput").value = "";
            state.cards.clear();
            loadAll("");
        });

        document.querySelectorAll("[data-source-search]").forEach((form) =>
            form.addEventListener("submit", (event) => {
                event.preventDefault();
                loadSource(form.dataset.sourceSearch, form.querySelector("input").value.trim());
            }));

        document.querySelectorAll(".mood-btn").forEach((button) =>
            button.addEventListener("click", () => loadMood(button.dataset.mood)));
        $("moodReroll").addEventListener("click", () => state.mood && loadMood(state.mood.id));
        $("moodSave").addEventListener("click", saveMix);
        $("moodDownload").addEventListener("click", () => {
            if (state.moodMix) downloadJson(`mood-${state.mood.id}-${stamp()}.json`, state.moodMix.export);
        });
        $("moodClose").addEventListener("click", closeMood);
    }

    // ---------- Inicio ----------

    async function init() {
        bindEvents();
        await loadFavoriteKeys();
        loadAll("");
    }

    init();
})();
