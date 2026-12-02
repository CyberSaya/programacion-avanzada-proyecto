// =====================================================================
// MediaCard: dibuja un item del formato común v1.0 como tarjeta.
// Todo se arma con createElement/textContent (nunca innerHTML con datos),
// porque los archivos importados de otros grupos son contenido no confiable.
// Es el equivalente en JS de Views/Shared/_MediaCard.cshtml.
// =====================================================================
(function () {
    "use strict";

    const TYPE_LABEL = { text: "Texto", image: "Imagen", gif: "GIF", video: "Video", audio: "Audio" };
    const TYPE_ICON = { text: "📝", image: "🖼️", gif: "🎞️", video: "🎬", audio: "🎵" };
    const dateFormat = new Intl.DateTimeFormat("es-CR", { day: "2-digit", month: "short", year: "numeric" });

    // Solo enlaces http(s): bloquea "javascript:" y similares.
    function safeUrl(value) {
        if (!value || typeof value !== "string") return null;
        try {
            const url = new URL(value);
            return url.protocol === "http:" || url.protocol === "https:" ? url.href : null;
        } catch {
            return null;
        }
    }

    function isDirectVideo(url) {
        const safe = safeUrl(url);
        return !!safe && /\.(mp4|webm|mov|m4v)$/i.test(new URL(safe).pathname);
    }

    function embedUrl(url) {
        const safe = safeUrl(url);
        if (!safe) return null;
        const u = new URL(safe);
        const host = u.hostname.replace(/^www\./, "");
        if ((host === "youtube.com" || host === "youtube-nocookie.com") && u.pathname.startsWith("/embed/")) return safe;
        if (host === "youtube.com" && u.pathname === "/watch" && u.searchParams.get("v"))
            return `https://www.youtube.com/embed/${encodeURIComponent(u.searchParams.get("v"))}`;
        if (host === "youtu.be") return `https://www.youtube.com/embed${u.pathname}`;
        if (host === "player.vimeo.com") return safe;
        return null;
    }

    function imageSrc(item) {
        return safeUrl(item.thumbnail) || (item.mediaType === "image" || item.mediaType === "gif" ? safeUrl(item.url) : null);
    }

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function img(src, alt) {
        const image = el("img");
        image.src = src;
        image.alt = alt || "";
        image.loading = "lazy";
        image.decoding = "async";
        image.addEventListener("error", () => image.closest(".media-frame")?.classList.add("is-broken"), { once: true });
        return image;
    }

    function formatDate(iso) {
        const date = new Date(iso);
        return isNaN(date) ? "" : dateFormat.format(date);
    }

    function buildFrame(item) {
        const frame = el("div", "media-frame");
        const url = safeUrl(item.url);
        const image = imageSrc(item);

        switch (item.mediaType) {
            case "video": {
                const embed = embedUrl(item.url);
                if (isDirectVideo(url)) {
                    const video = el("video");
                    video.controls = true;
                    video.preload = "none";
                    video.playsInline = true;
                    video.muted = false;
                    if (image) video.poster = image;
                    video.src = url;
                    frame.appendChild(video);
                } else if (embed) {
                    const iframe = el("iframe");
                    iframe.src = embed;
                    iframe.title = item.title || "Video";
                    iframe.loading = "lazy";
                    iframe.allowFullscreen = true;
                    iframe.setAttribute("allow", "accelerometer; encrypted-media; picture-in-picture");
                    frame.appendChild(iframe);
                } else if (image) {
                    frame.appendChild(img(image, item.title));
                }
                break;
            }
            case "audio": {
                const wrap = el("div", "audio-frame");
                if (image) wrap.appendChild(img(image, ""));
                if (url) {
                    const audio = el("audio");
                    audio.controls = true;
                    audio.preload = "none";
                    audio.src = url;
                    wrap.appendChild(audio);
                }
                frame.appendChild(wrap);
                break;
            }
            case "image":
            case "gif":
                if (image) frame.appendChild(img(image, item.title));
                break;
            default:
                if (image) {
                    frame.appendChild(img(image, ""));
                } else {
                    const text = el("div", "text-frame");
                    text.appendChild(el("span", null, TYPE_ICON[item.mediaType] || "📝"));
                    frame.appendChild(text);
                }
        }
        return frame;
    }

    /**
     * Crea la tarjeta.
     * @param {object} item    item del formato común
     * @param {object} source  fuente ({ id, name, category, icon? })
     * @param {object} opts    { isFavorite, onToggleFavorite(button), featured, moodLabel }
     */
    function create(item, source, opts = {}) {
        const card = el("article", `media-card media-${item.mediaType}${opts.featured ? " is-featured" : ""}`);
        card.dataset.key = `${source.id}|${item.id}`;

        card.appendChild(buildFrame(item));

        const body = el("div", "media-body");
        const meta = el("div", "media-meta");
        meta.appendChild(el("span", "chip", `${TYPE_ICON[item.mediaType] || ""} ${TYPE_LABEL[item.mediaType] || item.mediaType}`));
        const category = item.category || source.category;
        if (category) meta.appendChild(el("span", "chip chip-soft", category));
        if (opts.moodLabel) meta.appendChild(el("span", "chip chip-mood", opts.moodLabel));
        body.appendChild(meta);

        const title = el("h3", "media-title");
        const url = safeUrl(item.url);
        if (url) {
            const link = el("a", null, item.title || "(sin título)");
            link.href = url;
            link.target = "_blank";
            link.rel = "noopener noreferrer";
            title.appendChild(link);
        } else {
            title.textContent = item.title || "(sin título)";
        }
        body.appendChild(title);

        if (item.description) body.appendChild(el("p", "media-desc", item.description));
        card.appendChild(body);

        const actions = el("footer", "media-actions");
        actions.appendChild(el("span", "media-source", `${source.icon ? source.icon + " " : ""}${source.name}`));
        const time = el("time", null, formatDate(item.createdAt));
        time.dateTime = item.createdAt;
        time.title = "Fecha del contenido";
        actions.appendChild(time);

        if (opts.onToggleFavorite) {
            const fav = el("button", "icon-btn fav-btn");
            fav.type = "button";
            setFavoriteState(fav, !!opts.isFavorite);
            fav.addEventListener("click", () => opts.onToggleFavorite(fav));
            actions.appendChild(fav);
        }
        card.appendChild(actions);
        return card;
    }

    function setFavoriteState(button, isFavorite) {
        button.textContent = isFavorite ? "❤️" : "🤍";
        button.setAttribute("aria-pressed", String(isFavorite));
        button.title = isFavorite ? "Quitar de favoritos" : "Guardar en favoritos";
        button.setAttribute("aria-label", button.title);
    }

    window.MediaCard = { create, setFavoriteState, safeUrl };
})();
