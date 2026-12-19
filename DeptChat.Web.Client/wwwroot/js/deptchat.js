// Browser helpers for the DeptChat web app (called from C# via IJSRuntime).
// Keep this file small and free of app logic: storage, scrolling, audio, clipboard, notifications.
window.deptchat = (function () {
    "use strict";

    function safe(fn, fallback) {
        try { return fn(); } catch (e) { return fallback; }
    }

    // ---------- storage ----------
    const storage = {
        load: (key) => safe(() => localStorage.getItem(key) ?? sessionStorage.getItem(key), null),
        save: (key, value, persistent) => safe(() => {
            const keep = persistent ? localStorage : sessionStorage;
            const drop = persistent ? sessionStorage : localStorage;
            keep.setItem(key, value);
            drop.removeItem(key);
            return true;
        }, false),
        saveLocal: (key, value) => safe(() => { localStorage.setItem(key, value); return true; }, false),
        loadLocal: (key) => safe(() => localStorage.getItem(key), null),
        isPersistent: (key) => safe(() => localStorage.getItem(key) !== null, false),
        remove: (key) => {
            safe(() => localStorage.removeItem(key));
            safe(() => sessionStorage.removeItem(key));
        },
        // Calls back when another tab signs out (the key is removed from localStorage).
        watch: (ref, key) => {
            window.addEventListener("storage", (e) => {
                if (e.key === key && e.newValue === null) {
                    ref.invokeMethodAsync("OnSignedOutElsewhere");
                }
            });
        }
    };

    function deviceId() {
        return safe(() => {
            let id = localStorage.getItem("deptchat_device_id");
            if (!id) {
                id = (crypto.randomUUID ? crypto.randomUUID() : String(Date.now()) + Math.random().toString(16).slice(2));
                localStorage.setItem("deptchat_device_id", id);
            }
            return id;
        }, "web-unknown");
    }

    function deviceName() {
        const ua = navigator.userAgent || "";
        let browser = "Browser";
        if (/Edg\//.test(ua)) browser = "Edge";
        else if (/OPR\//.test(ua)) browser = "Opera";
        else if (/Firefox\//.test(ua)) browser = "Firefox";
        else if (/Chrome\//.test(ua)) browser = "Chrome";
        else if (/Safari\//.test(ua)) browser = "Safari";
        let os = "";
        if (/Windows/.test(ua)) os = "Windows";
        else if (/Android/.test(ua)) os = "Android";
        else if (/iPhone|iPad|iPod/.test(ua)) os = "iOS";
        else if (/Mac OS X/.test(ua)) os = "macOS";
        else if (/Linux/.test(ua)) os = "Linux";
        return os ? browser + " on " + os : browser;
    }

    // ---------- scrolling ----------
    const scroll = {
        // Pinned bar: bring one message into view and flash it briefly. Returns false if it isn't loaded.
        toElement: (id) => {
            const target = document.getElementById(id);
            if (!target) return false;
            target.scrollIntoView({ block: "center", behavior: "smooth" });
            target.classList.add("flash");
            setTimeout(() => target.classList.remove("flash"), 1600);
            return true;
        },
        // Photos finish loading after the first scroll and push the last message out of view,
        // so stay pinned to the bottom as each still-loading image arrives (unless the user scrolled up).
        toBottom: (el) => {
            if (!el) return;
            el.scrollTop = el.scrollHeight;
            el.querySelectorAll("img").forEach((img) => {
                if (img.complete) return;
                img.addEventListener("load", () => {
                    if ((el.scrollHeight - el.scrollTop - el.clientHeight) < img.clientHeight + 160) el.scrollTop = el.scrollHeight;
                }, { once: true });
            });
        },
        isNearBottom: (el) => el ? (el.scrollHeight - el.scrollTop - el.clientHeight) < 120 : true,
        height: (el) => el ? el.scrollHeight : 0,
        // After older messages are prepended, keep the same messages in view.
        keepPosition: (el, oldHeight) => { if (el) el.scrollTop = el.scrollHeight - oldHeight + el.scrollTop; },
        watch: (el, ref) => {
            if (!el) return;
            let ticking = false;
            el.addEventListener("scroll", () => {
                if (ticking) return;
                ticking = true;
                requestAnimationFrame(() => {
                    ticking = false;
                    const nearTop = el.scrollTop < 80;
                    const nearBottom = (el.scrollHeight - el.scrollTop - el.clientHeight) < 120;
                    ref.invokeMethodAsync("OnScrollChanged", nearTop, nearBottom);
                });
            }, { passive: true });
        }
    };

    // ---------- page visibility ----------
    const visibility = {
        isVisible: () => !document.hidden,
        watch: (ref) => {
            document.addEventListener("visibilitychange", () => {
                ref.invokeMethodAsync("OnVisibilityChanged", !document.hidden);
            });
        }
    };

    // ---------- Esc key ----------
    // Esc closes the top-most thing only: a dialog / photo viewer handles Esc itself (nothing else
    // happens), an open menu closes, otherwise the chat is asked to close (OnEscapePressed).
    const escHandlers = new Map();
    let escNextId = 1;
    const escape = {
        watch: (ref) => {
            const handler = (e) => {
                if (e.key !== "Escape" || e.defaultPrevented || e.isComposing) return;
                if (document.querySelector('[role="dialog"]')) return;
                const backdrop = document.querySelector(".menu-backdrop");
                if (backdrop) { e.preventDefault(); backdrop.click(); return; }
                e.preventDefault();
                ref.invokeMethodAsync("OnEscapePressed");
            };
            const id = escNextId++;
            escHandlers.set(id, handler);
            document.addEventListener("keydown", handler);
            return id;
        },
        unwatch: (id) => {
            const handler = escHandlers.get(id);
            if (handler) { document.removeEventListener("keydown", handler); escHandlers.delete(id); }
        }
    };

    // ---------- composer ----------
    const composer = {
        // Enter sends, Shift+Enter makes a new line; the textarea grows with its content.
        attach: (el, ref) => {
            if (!el || el.__deptchatAttached) return;
            el.__deptchatAttached = true;
            const grow = () => { el.style.height = "auto"; el.style.height = Math.min(el.scrollHeight, 160) + "px"; };
            el.addEventListener("input", grow);
            el.addEventListener("keydown", (e) => {
                if (e.key === "Enter" && !e.shiftKey && !e.isComposing) {
                    e.preventDefault();
                    ref.invokeMethodAsync("OnEnterPressed", el.value);
                }
            });
            el.addEventListener("paste", (e) => {
                const items = e.clipboardData ? e.clipboardData.files : null;
                if (items && items.length > 0) {
                    const input = document.getElementById(el.dataset.fileInput);
                    if (input) {
                        const dt = new DataTransfer();
                        dt.items.add(items[0]);
                        input.files = dt.files;
                        input.dispatchEvent(new Event("change", { bubbles: true }));
                        e.preventDefault();
                    }
                }
            });
            grow();
        },
        reset: (el) => { if (el) { el.value = ""; el.style.height = "auto"; } },
        focus: (el) => { if (el) el.focus(); }
    };

    // Drag-and-drop of a file onto the chat forwards it to the hidden file input.
    function attachDrop(zone, inputId) {
        if (!zone || zone.__deptchatDrop) return;
        zone.__deptchatDrop = true;
        zone.addEventListener("dragover", (e) => { e.preventDefault(); zone.classList.add("drop-active"); });
        zone.addEventListener("dragleave", () => zone.classList.remove("drop-active"));
        zone.addEventListener("drop", (e) => {
            e.preventDefault();
            zone.classList.remove("drop-active");
            const files = e.dataTransfer ? e.dataTransfer.files : null;
            const input = document.getElementById(inputId);
            if (files && files.length > 0 && input) {
                const dt = new DataTransfer();
                dt.items.add(files[0]);
                input.files = dt.files;
                input.dispatchEvent(new Event("change", { bubbles: true }));
            }
        });
    }

    // ---------- clipboard & notifications ----------
    async function copy(text) {
        try { await navigator.clipboard.writeText(text); return true; } catch (e) { /* blocked: try the old way */ }
        // Fallback for browsers or frames that block the Clipboard API: copy through a hidden text box.
        try {
            const ta = document.createElement("textarea");
            ta.value = text;
            ta.setAttribute("readonly", "");
            ta.style.position = "fixed";
            ta.style.opacity = "0";
            document.body.appendChild(ta);
            ta.select();
            const ok = document.execCommand("copy");
            document.body.removeChild(ta);
            return ok;
        } catch (e) { return false; }
    }

    const notify = {
        permission: () => ("Notification" in window) ? Notification.permission : "unsupported",
        request: async () => ("Notification" in window) ? await Notification.requestPermission() : "unsupported",
        show: (title, body) => {
            if (!("Notification" in window) || Notification.permission !== "granted" || !document.hidden) return;
            try { new Notification(title, { body: body, icon: "favicon.svg" }); } catch (e) { }
        }
    };

    // ---------- voice recording ----------
    // The Android app only plays "[voice:data:audio/m4a;base64,...]", so record AAC in MP4 only.
    const RECORD_TYPES = ["audio/mp4;codecs=mp4a.40.2", "audio/mp4"];
    let rec = null;

    function recordType() {
        if (!window.MediaRecorder || !navigator.mediaDevices) return null;
        for (const t of RECORD_TYPES) {
            if (MediaRecorder.isTypeSupported(t)) return t;
        }
        return null;
    }

    const voice = {
        isSupported: () => recordType() !== null,
        start: async () => {
            const type = recordType();
            if (!type) return "unsupported";
            let stream;
            try {
                stream = await navigator.mediaDevices.getUserMedia({ audio: true });
            } catch (e) {
                return "denied";
            }
            const chunks = [];
            const recorder = new MediaRecorder(stream, { mimeType: type, audioBitsPerSecond: 64000 });
            recorder.ondataavailable = (e) => { if (e.data && e.data.size > 0) chunks.push(e.data); };
            recorder.start(250);
            rec = { recorder, stream, chunks, startedAt: Date.now(), elapsedBefore: 0, type };
            return "ok";
        },
        elapsed: () => {
            if (!rec) return 0;
            const running = rec.recorder.state === "recording" ? (Date.now() - rec.startedAt) : 0;
            return Math.round((rec.elapsedBefore + running) / 1000);
        },
        // Stops recording; returns { base64, seconds, previewUrl } or null.
        stop: () => new Promise((resolve) => {
            if (!rec) { resolve(null); return; }
            const r = rec;
            const finish = () => {
                const seconds = Math.max(1, Math.round((r.elapsedBefore + (r.stoppedAt - r.startedAt)) / 1000));
                r.stream.getTracks().forEach((t) => t.stop());
                const blob = new Blob(r.chunks, { type: "audio/mp4" });
                const reader = new FileReader();
                reader.onloadend = () => {
                    const dataUrl = String(reader.result || "");
                    const comma = dataUrl.indexOf(",");
                    resolve({ base64: comma >= 0 ? dataUrl.substring(comma + 1) : "", seconds: seconds, previewUrl: URL.createObjectURL(blob) });
                };
                reader.readAsDataURL(blob);
            };
            r.stoppedAt = Date.now();
            if (r.recorder.state === "inactive") { finish(); }
            else { r.recorder.onstop = finish; r.recorder.stop(); }
            rec = null;
        }),
        cancel: () => {
            if (!rec) return;
            try { rec.recorder.stop(); } catch (e) { }
            rec.stream.getTracks().forEach((t) => t.stop());
            rec = null;
        },
        revoke: (url) => { if (url) safe(() => URL.revokeObjectURL(url)); }
    };

    // ---------- camera ----------
    // Phones/tablets: the camera input (capture) opens the device's own camera app.
    // Laptops/desktops: a webcam window in the page; the taken photo (at most 1280 px JPEG) is put into
    // the hidden camera input, so it continues exactly like a picked picture (OnFileSelectedAsync).
    const CAMERA_MAX_SIDE = 1280;
    let cam = null;        // { stream, video }
    let camStarting = 0;   // bumped by stop(): a start that finishes later throws its stream away
    let camPhoto = null;   // Blob of the last taken photo

    function stopTracks(stream) { if (stream) stream.getTracks().forEach((t) => safe(() => t.stop())); }

    const camera = {
        // "capture" (touch device), "webcam" (can use getUserMedia here) or "none"
        mode: () => {
            const touch = window.matchMedia && window.matchMedia("(pointer: coarse)").matches && navigator.maxTouchPoints > 0;
            if (touch) return "capture";
            return (navigator.mediaDevices && navigator.mediaDevices.getUserMedia) ? "webcam" : "none";
        },
        // Camera permission for this site: "granted", "prompt" (the browser will ask), "denied" or "unknown".
        permission: async () => {
            try {
                if (!navigator.permissions || !navigator.permissions.query) return "unknown";
                const p = await navigator.permissions.query({ name: "camera" });
                return p.state || "unknown";
            } catch (e) { return "unknown"; } // e.g. Firefox does not know "camera"
        },
        // Returns "ok", "denied", "notfound", "busy", "timeout", "insecure", "unsupported" or "stopped".
        // While the browser's permission question is open the wait has no limit (the person may still
        // answer); with permission already given, a camera that doesn't start within 15 s is "timeout".
        start: async (video, waitForAnswer) => {
            camera.stop();
            if (!window.isSecureContext) return "insecure";
            if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia || !video) return "unsupported";
            const token = ++camStarting;
            const request = navigator.mediaDevices.getUserMedia({ video: { width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false });
            let stream;
            try {
                stream = waitForAnswer
                    ? await request
                    : await Promise.race([request, new Promise((_, reject) => setTimeout(() => reject({ name: "Timeout" }), 15000))]);
            } catch (e) {
                const n = e && e.name;
                if (token !== camStarting) return "stopped";
                if (n === "Timeout") {
                    camStarting++;
                    request.then(stopTracks, () => { }); // a stream that still arrives later is switched off
                    return "timeout";
                }
                if (n === "NotAllowedError" || n === "SecurityError") return "denied";
                if (n === "NotFoundError" || n === "OverconstrainedError") return "notfound";
                if (n === "NotReadableError" || n === "AbortError") return "busy";
                return "unsupported";
            }
            if (token !== camStarting) { stopTracks(stream); return "stopped"; }
            cam = { stream, video };
            video.srcObject = stream;
            // Not awaited: on some PCs play() only settles once the first frame arrives (or never while hidden).
            safe(() => { const p = video.play(); if (p && p.catch) p.catch(() => { }); });
            return "ok";
        },
        // Takes a photo from the live video; returns a preview URL (object URL) or null.
        take: () => new Promise((resolve) => {
            if (!cam || !cam.video.videoWidth) { resolve(null); return; }
            const v = cam.video;
            const scale = Math.min(1, CAMERA_MAX_SIDE / Math.max(v.videoWidth, v.videoHeight));
            const canvas = document.createElement("canvas");
            canvas.width = Math.round(v.videoWidth * scale);
            canvas.height = Math.round(v.videoHeight * scale);
            canvas.getContext("2d").drawImage(v, 0, 0, canvas.width, canvas.height);
            canvas.toBlob((blob) => {
                camPhoto = blob;
                resolve(blob ? URL.createObjectURL(blob) : null);
            }, "image/jpeg", 0.85);
        }),
        // Hands the taken photo to the hidden camera input (same path as a picked picture).
        use: (inputId) => {
            const input = document.getElementById(inputId);
            if (!camPhoto || !input) return false;
            const d = new Date();
            const p = (n) => String(n).padStart(2, "0");
            const name = `camera-${d.getFullYear()}${p(d.getMonth() + 1)}${p(d.getDate())}-${p(d.getHours())}${p(d.getMinutes())}${p(d.getSeconds())}.jpg`;
            const dt = new DataTransfer();
            dt.items.add(new File([camPhoto], name, { type: "image/jpeg" }));
            input.files = dt.files;
            input.dispatchEvent(new Event("change", { bubbles: true }));
            camPhoto = null;
            return true;
        },
        // Turns the webcam off (also cancels a start that is still waiting for permission).
        stop: () => {
            camStarting++;
            if (cam) {
                stopTracks(cam.stream);
                safe(() => { cam.video.srcObject = null; });
                cam = null;
            }
        },
        focus: (el) => { if (el) safe(() => el.focus()); }
    };

    // ---------- audio playback (one voice note at a time) ----------
    let player = null;
    let playerRef = null;
    let playerId = null;

    const audio = {
        play: (ref, id, src, rate) => {
            if (playerId !== id) {
                audio.stop();
                // Mobile stores "audio/m4a"; browsers recognise "audio/mp4" for the same data.
                const fixed = src.replace(/^data:audio\/m4a;/i, "data:audio/mp4;");
                player = new Audio(fixed);
                playerId = id;
                playerRef = ref;
                player.ontimeupdate = () => playerRef && playerRef.invokeMethodAsync("OnAudioProgress", playerId, player.currentTime, isFinite(player.duration) ? player.duration : 0);
                player.onended = () => { const r = playerRef, i = playerId; audio.stop(); r && r.invokeMethodAsync("OnAudioEnded", i); };
                player.onerror = () => { const r = playerRef, i = playerId; audio.stop(); r && r.invokeMethodAsync("OnAudioError", i); };
            }
            player.playbackRate = rate || 1;
            player.play().catch(() => { const r = playerRef, i = playerId; audio.stop(); r && r.invokeMethodAsync("OnAudioError", i); });
        },
        pause: () => { if (player) player.pause(); },
        setRate: (rate) => { if (player) player.playbackRate = rate; },
        stop: () => {
            if (player) {
                player.ontimeupdate = null; player.onended = null; player.onerror = null;
                try { player.pause(); } catch (e) { }
            }
            player = null; playerId = null; playerRef = null;
        }
    };

    return { storage, deviceId, deviceName, scroll, visibility, escape, composer, attachDrop, copy, notify, voice, camera, audio };
})();
