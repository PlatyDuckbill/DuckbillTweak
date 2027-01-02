"use strict";

(() => {
    if (!isShopUrl(new URL(location.href)) || location.hash === crystalScanHash) return;
    const version = chrome.runtime.getManifest().version;
    const reapplying = globalThis.duckbillCrystalReapply === true;
    delete globalThis.duckbillCrystalReapply;
    const instance = crypto.randomUUID();
    document.documentElement.dataset.dbtwFilterInstance = instance;
    const isCurrent = () => document.documentElement.dataset.dbtwFilterInstance === instance;
    if (reapplying) {
        document.querySelectorAll(".dbtw-shop-owned-badge, .dbtw-shop-bundle-badge, .dbtw-shop-detail").forEach(el => el.remove());
        document.querySelectorAll(".dbtw-shop-owned-hidden, .dbtw-shop-pending").forEach(card =>
            card.classList.remove("dbtw-shop-owned-hidden", "dbtw-shop-pending"));
    }

    chrome.runtime.onMessage.addListener((message, sender, respond) => {
        if (isCurrent() && sender.id === chrome.runtime.id && message?.action === "shop-filter-version")
            respond({ version });
    });

    let state = initialOwnership();
    let scheduled = false;
    let storageChanged = false;
    let inventoryAvailable = false;
    const cards = new Map();
    const managedCards = new Set();
    const jobs = new Map();
    const attempted = new Set();
    let inFlight = 0;
    let nextDetailRequest = 0;
    let detailPausedUntil = 0;
    let pagination;
    const detail = document.createElement("details");
    detail.className = "dbtw-shop-detail";
    const summary = detail.appendChild(document.createElement("summary"));
    const actions = detail.appendChild(document.createElement("div"));
    const detailTitle = actions.appendChild(document.createElement("strong"));
    const toggle = actions.appendChild(document.createElement("button"));
    toggle.type = "button";
    const list = actions.appendChild(document.createElement("div"));
    const hint = actions.appendChild(document.createElement("small"));
    const manager = actions.appendChild(document.createElement("button"));
    manager.type = "button";
    manager.textContent = "보유 목록 관리";
    manager.onclick = () => save({ action: "open" });
    const feedback = actions.appendChild(document.createElement("p"));
    feedback.setAttribute("role", "status");

    function schedule() {
        if (!isCurrent() || scheduled) return;
        scheduled = true;
        requestAnimationFrame(() => {
            scheduled = false;
            render();
        });
    }

    function readId(link) {
        try { return productId(new URL(link.href)); }
        catch { return null; }
    }

    function safeCard(link, id) {
        const container = link.closest("li, article");
        if (!container) return link;
        const ids = new Set(Array.from(container.querySelectorAll("a[href]"), readId).filter(Boolean));
        return ids.size === 1 && ids.has(id) ? container : link;
    }

    function applyState(next) {
        if (!isCurrent()) return;
        if (state.mode !== next?.mode) pagination = null;
        state = next ?? initialOwnership();
        const profile = state.profiles[state.active];
        inventoryAvailable = Object.keys(profile.items).length > 0 || Object.keys(profile.products).length > 0;
        render();
    }

    function queueDetail(id, card, status) {
        // A new profile can start checking parts directly on a detail page.
        if (state.mode === "off" || document.visibilityState === "hidden" || (!inventoryAvailable && card !== detail) || status.exception ||
            productMapping(state, id) || state.catalog?.[id]?.detailChecked === crystalDetailRevision || attempted.has(id) ||
            Date.now() < detailPausedUntil || jobs.size >= 40)
            return;
        const bounds = card.getBoundingClientRect();
        if (bounds.bottom < -200 || bounds.top > innerHeight + 600 || jobs.has(id)) return;
        jobs.set(id, { started: false, deadline: Date.now() + 5500 });
        setTimeout(schedule, 5500);
    }

    function pumpDetails() {
        if (!isCurrent() || state.mode === "off" || document.visibilityState === "hidden" ||
            Date.now() < detailPausedUntil)
            return;
        for (const [id, job] of jobs) {
            if (inFlight >= 2) break;
            if (job.started) continue;
            if ((!inventoryAvailable && productId(new URL(location.href)) !== id) ||
                state.catalog?.[id]?.detailChecked === crystalDetailRevision ||
                productMapping(state, id) || productFilterException(state, id)) {
                jobs.delete(id);
                continue;
            }
            job.started = true;
            inFlight++;
            void learnDetail(id);
        }
    }

    async function learnDetail(id) {
        const now = Date.now();
        const delay = Math.max(0, nextDetailRequest - now);
        nextDetailRequest = now + delay + 260;
        try {
            if (delay) await catalogPause(delay);
            if (!isCurrent() || state.mode === "off" || document.visibilityState === "hidden" ||
                (!inventoryAvailable && productId(new URL(location.href)) !== id) ||
                Date.now() < detailPausedUntil)
                return;
            attempted.add(id);
            const detail = await captureCrystalDetail(id);
            if (detail?.limited) {
                attempted.delete(id);
                detailPausedUntil = Date.now() + 30000;
                for (const [queued, job] of jobs)
                    if (!job.started) jobs.delete(queued);
                setTimeout(schedule, 30000);
            } else if (detail) {
                await chrome.runtime.sendMessage({ action: "learn-detail", id, detail });
            }
        } catch { /* Unknown products remain visible when detail or extension access is unavailable. */ }
        finally {
            inFlight--;
            jobs.delete(id);
            schedule();
            pumpDetails();
        }
    }

    async function loadShortList(grid) {
        if (state.mode !== "hide" || grid?.dataset.dbtwPagination !== "ready" ||
            document.visibilityState === "hidden" || grid.getBoundingClientRect().bottom > innerHeight + 160 ||
            !grid.querySelector(".dbtw-shop-owned-hidden")) return;

        if (pagination?.grid !== grid) pagination = { grid, pending: false, stopped: false, failures: 0, busy: 0 };
        const current = pagination;
        if (current.pending || current.stopped) return;
        current.pending = true;
        const result = await requestCrystalPage(grid);
        if (pagination !== current) return;
        if (result === "end" || result === "unsupported") current.stopped = true;
        else if (result === "error" && ++current.failures >= 2) current.stopped = true;
        else if (result === "busy" && ++current.busy >= 10) current.stopped = true;
        else if (result === "loaded") {
            current.failures = 0;
            current.busy = 0;
        }
        if (current.stopped) return;
        await catalogPause(result === "error" ? 2000 : 300);
        current.pending = false;
        schedule();
    }

    function render() {
        if (!isCurrent()) return;
        const url = new URL(location.href);
        const path = url.pathname;
        const id = productId(url);
        const storefront = id !== null || isShopListingUrl(url);
        const found = new Map();
        if (storefront && (state.mode !== "off" || reapplying)) {
            for (const link of document.querySelectorAll('a[href*="/home/detail/" i]')) {
                const linkId = readId(link);
                if (linkId === null || linkId === id) continue;
                const card = safeCard(link, linkId);
                const exception = found.get(card)?.exception ?? namedFilterException(link.textContent) ??
                    (link.closest("#item_li") ? categoryFilterException(path) : null);
                found.set(card, { linkId, exception });
            }
        }
        for (const [card, badge] of cards) {
            if (found.has(card) && card.isConnected) continue;
            badge?.remove();
            card.classList.remove("dbtw-shop-owned-hidden", "dbtw-shop-pending");
            cards.delete(card);
        }
        for (const card of managedCards) {
            if (found.has(card) && card.isConnected) continue;
            card.classList.remove("dbtw-shop-filtered-card");
            card.style.removeProperty("--dbtw-card-display");
            managedCards.delete(card);
        }
        for (const [card, { linkId, exception }] of found) {
            if (reapplying && !managedCards.has(card)) {
                // An older script may still respond to scroll in this document.
                card.classList.remove("dbtw-shop-hidden", "dbtw-shop-checking");
                card.style.setProperty("--dbtw-card-display", getComputedStyle(card).display);
                card.classList.add("dbtw-shop-filtered-card");
                managedCards.add(card);
            }
            const status = state.mode === "off" ? {} : productStatus(state, linkId, exception);
            const hidden = status.owned && state.mode === "hide";
            card.classList.toggle("dbtw-shop-owned-hidden", hidden);
            queueDetail(linkId, card, status);
            const checking = state.mode === "hide" && !hidden && !status.exception &&
                !productMapping(state, linkId) && card.matches("#item_li li") && jobs.get(linkId)?.deadline > Date.now();
            card.classList.toggle("dbtw-shop-pending", checking);
            let badge = cards.get(card);
            const label = status.bundle ? bundleLabel(status) : status.owned ? "보유 중" : "";
            if (!label || hidden) {
                badge?.remove();
                if (hidden || checking) cards.set(card, null);
                else cards.delete(card);
                continue;
            }
            if (!badge?.isConnected) {
                badge = card.appendChild(document.createElement("span"));
                cards.set(card, badge);
            }
            badge.className = status.owned || status.partial ? "dbtw-shop-owned-badge" : "dbtw-shop-bundle-badge";
            badge.classList.toggle("dbtw-shop-partial", status.partial);
            const description = status.bundle ? bundleDescription(status) : "";
            if (badge.title !== description) badge.title = description;
            if (status.bundle) badge.setAttribute("aria-label", label + "\n" + description);
            else badge.removeAttribute("aria-label");
            if (badge.textContent !== label) badge.textContent = label;
        }
        if (id === null) detail.remove();
        else renderDetail(id);
        pumpDetails();
        if (storefront) void loadShortList(document.getElementById("item_li"));
    }

    async function save(message) {
        feedback.textContent = "";
        try {
            const result = await chrome.runtime.sendMessage({ ...message, profile: state.active });
            if (!result?.ok) throw new Error(result?.error ?? "확장 프로그램에 연결할 수 없습니다.");
        } catch (error) {
            feedback.textContent = error.message;
            schedule();
        }
    }

    function renderDetail(id) {
        const mapping = productMapping(state, id);
        const pageName = document.title.split("|")[0].trim();
        const name = mapping?.name ?? state.catalog?.[id]?.name ?? pageName;
        const status = productStatus(state, id, namedFilterException(pageName));
        detailTitle.textContent = name;
        if (!detail.isConnected) document.body.append(detail);
        queueDetail(id, detail, status);
        toggle.hidden = Boolean(status.exception || status.unresolved);
        hint.textContent = status.bundle ? bundleHint(status) : "";
        const focused = list.contains(document.activeElement) ? document.activeElement.dataset.item : null;
        list.replaceChildren();
        if (status.exception) {
            summary.textContent = "보유 필터 제외";
            list.textContent = `${filterExceptionLabels[status.exception]} 상품은 상점에 계속 표시됩니다.`;
            return;
        }
        const label = status.bundle ? bundleLabel(status) : status.owned ? "보유 중" : "보유 체크";
        // The shop can read its own DOM. Keep character names in extension pages.
        summary.textContent = `Duckbill · ${label}`;
        toggle.textContent = status.bundle ? (status.owned ? "전체 체크 해제" : "구성품 모두 체크")
            : status.owned ? "보유 해제" : "보유로 체크";
        toggle.onclick = () => save({ action: "product", id, name, owned: !status.owned });
        for (const part of status.parts) {
            const row = list.appendChild(document.createElement("label"));
            const input = row.appendChild(document.createElement("input"));
            input.type = "checkbox";
            input.checked = part.checked === true;
            input.disabled = part.item === null;
            input.dataset.item = String(part.item);
            input.onchange = () => save({ action: "item", productId: id, id: part.item, name: part.name, owned: input.checked });
            row.append(part.name);
            if (status.bundle) row.appendChild(document.createElement("small")).textContent = partState(part);
            if (focused === input.dataset.item) input.focus({ preventScroll: true });
        }
    }

    chrome.storage.onChanged.addListener((changes, area) => {
        if (area !== "local" || !changes[ownershipKey]) return;
        storageChanged = true;
        applyState(changes[ownershipKey].newValue);
    });
    chrome.storage.local.get(ownershipKey).then(data => {
        if (storageChanged) return;
        applyState(data[ownershipKey]);
    }).catch(() => {});
    const observer = new MutationObserver(records => {
        if (records.some(record => !detail.contains(record.target) &&
            (record.type === "attributes" || [...record.addedNodes, ...record.removedNodes]
                .some(node => node !== detail && !(node instanceof Element && node.matches(".dbtw-shop-owned-badge, .dbtw-shop-bundle-badge, .dbtw-shop-badge")) &&
                    !(record.target instanceof Element && record.target.matches(".dbtw-shop-owned-badge, .dbtw-shop-bundle-badge, .dbtw-shop-badge"))))))
            schedule();
    });
    observer.observe(document.body, { childList: true, subtree: true, attributes: true,
        attributeFilter: ["href", "data-dbtw-pagination"] });
    window.addEventListener("scroll", schedule, { passive: true });
    window.addEventListener("resize", schedule);
    document.addEventListener("visibilitychange", schedule);
    window.addEventListener("popstate", schedule);
})();
