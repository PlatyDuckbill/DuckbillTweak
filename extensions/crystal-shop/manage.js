"use strict";

const element = id => document.getElementById(id);
const rows = element("rows");
const toolsView = element("tools");
const profile = element("profile");
const search = element("search");
let view = "products";
let filter = "all";
const bundles = element("bundles");
const expanded = new Set();
let bundlesOnly = false;
let category = "";
const categories = element("categories");
let products = [];
const filters = document.querySelectorAll("[data-filter]");
const nav = document.querySelectorAll("[data-view]");
const scanStatus = element("scan-status");
const create = element("create");
const fileInput = element("file");
const statusLine = element("status");
const restoreConfirm = element("restore-confirm");
const catalogRefresh = element("catalog-refresh");
const catalogStop = element("catalog-stop");
const pageSize = 24;
let dismiss;
element("version").textContent = "v" + chrome.runtime.getManifest().version;
let state = initialOwnership();
let page = 0;
let fileAction = "import";
let pendingBackup = null;
let catalogRun;

function status(text, error = false) {
    clearTimeout(dismiss);
    statusLine.textContent = text;
    dismiss = setTimeout(() => { statusLine.textContent = ""; }, error ? 10000 : 5500);
    statusLine.toggleAttribute("data-error", error);
}

async function perform(message, success = "") {
    try {
        const result = await request(message);
        status(typeof success === "function" ? success(result) : success);
        return true;
    } catch (error) {
        status(error.message, true);
        render();
        return false;
    }
}

function render() {
    fillProfiles(profile, state);
    showMode(state.mode);
    element("mode-note").textContent = {
        mark: "보유한 상품에 ‘보유 중’ 표시를 붙입니다.",
        hide: "보유한 상품은 숨기고, 일부만 보유한 세트는 표시합니다.",
        off: "상점 목록에 보유 표시와 숨김을 적용하지 않습니다.",
    }[state.mode];
    products = productEntries(state);
    updateCounts();
    showHeading();
    renderRows();
}

// The shop's own category names, from the last scan or the list shipped with the extension.
function productCategory(id) {
    return state.catalog?.[id]?.category ?? crystalCategory(id) ?? crystalCategory(crystalProductAliases[id]) ?? "기타";
}

function scoped() {
    return products.filter(([id, , product]) =>
        (!category || (!product.exception && productCategory(Number(id)) === category)) && (!bundlesOnly || product.bundle));
}

function updateCounts() {
    const entries = scoped();
    const totals = { all: 0, owned: 0, partial: 0, unchecked: 0, excluded: 0 };
    for (const [, , product] of entries) {
        totals[group(product)]++;
        if (!product.exception) totals.all++;
    }
    totals.excluded = products.filter(([, , product]) => product.exception).length;
    for (const button of filters) setCount(button, totals[button.dataset.filter].toLocaleString("ko"));
    setCount(bundles, products.filter(([, , product]) => product.bundle).length.toLocaleString("ko"));

    const groups = new Map([["", []], ...crystalCategoryNames.map(name => [name, []])]);
    for (const entry of products) {
        if (entry[2].exception) continue;
        const name = productCategory(Number(entry[0]));
        if (!groups.has(name)) groups.set(name, []);
        groups.get("").push(entry);
        groups.get(name).push(entry);
    }
    const focused = categories.contains(document.activeElement) ? document.activeElement.dataset.category : null;
    categories.replaceChildren();
    for (const [name, list] of groups) {
        if (name && !list.length) continue;
        const button = categories.appendChild(document.createElement("button"));
        button.textContent = name || "전체";
        button.dataset.category = name;
        setCount(button, ownedTotals(list).map(count => count.toLocaleString("ko")).join("/"));
        button.onclick = () => { category = name; bundlesOnly = false; filter = "all"; openProducts(); };
    }
    if (focused !== null) [...categories.children].find(button => button.dataset.category === focused)?.focus();
}

function setCount(button, text) {
    (button.querySelector("span") ?? button.appendChild(document.createElement("span"))).textContent = text;
}

function showHeading() {
    const shop = view === "products";
    const excluded = filter === "excluded";
    element("heading").textContent = view === "tools" ? "데이터 관리" : view === "items" ? "보유 아이템"
        : excluded ? "필터 제외" : bundlesOnly ? "세트 상품" : category || "전체 상품";
    const [owned, total] = ownedTotals(scoped());
    element("summary").textContent = view === "tools" ? "" : view === "items"
        ? Object.keys(state.profiles[state.active].items).length.toLocaleString("ko") + "개"
        : excluded ? "보유 여부와 관계없이 상점에 항상 표시합니다."
        : `${total.toLocaleString("ko")}개 중 ${owned.toLocaleString("ko")}개 보유`;
    for (const button of categories.children)
        button.setAttribute("aria-pressed", shop && !excluded && !bundlesOnly && button.dataset.category === category);
    bundles.setAttribute("aria-pressed", shop && bundlesOnly && !excluded);
    for (const button of filters) button.setAttribute("aria-pressed", shop && button.dataset.filter === filter);
}

function group(product) {
    return product.exception ? "excluded" : product.owned ? "owned" : product.partial ? "partial" : "unchecked";
}
function switchView(next) {
    view = next;
    page = 0;
    search.value = "";
    filter = "all";
    category = "";
    bundlesOnly = false;
    expanded.clear();
    openView();
    window.scrollTo(0, 0);
}
// Sidebar choices always lead back to the product list.
function openProducts() {
    if (view !== "products") search.value = "";
    view = "products";
    page = 0;
    openView();
}
function openView() {
    for (const button of nav) {
        if (button.dataset.view === view) button.setAttribute("aria-current", "page");
        else button.removeAttribute("aria-current");
    }
    toolsView.hidden = view !== "tools";
    element("collection").hidden = !toolsView.hidden;
    updateCounts();
    showHeading();
    renderRows();
}

for (const button of nav) button.onclick = () => switchView(button.dataset.view);
bundles.onclick = () => {
    bundlesOnly = view !== "products" || filter === "excluded" || !bundlesOnly;
    category = "";
    if (filter === "excluded") filter = "all";
    openProducts();
};
for (const button of filters) button.onclick = () => {
    if (button.dataset.filter === "excluded") { category = ""; bundlesOnly = false; }
    filter = button.dataset.filter;
    openProducts();
};
for (const button of modeButtons) button.onclick = () => perform({ action: "mode", mode: button.dataset.mode });
element("new-profile").onclick = () => create.showModal();
element("close-create").onclick = () => create.close();

catalogRefresh.onclick = async () => {
    if (catalogRun) return;
    const run = new AbortController();
    catalogRun = run;
    catalogRefresh.disabled = true;
    try {
        element("restore").disabled = true;
        catalogStop.parentElement.hidden = false;
        scanStatus.textContent = "상점 목록을 불러오는 중입니다.";
        const result = await scanCrystalCatalog({
            signal: run.signal,
            report: text => { scanStatus.textContent = text; },
            publish: (products, detail = false) => request({ action: "catalog", products, detail }),
        });
        const notices = [];
        if (result.excluded) notices.push(`보유 필터 제외 ${result.excluded}개`);
        if (result.unconfirmed) notices.push(`끝까지 확인하지 못한 페이지 ${result.unconfirmed}개`);
        if (result.detailFailures) notices.push(`상세 확인 실패 ${result.detailFailures}개`);
        if (result.limited) notices.push("상점 요청 제한으로 구성 확인 중단");
        if (result.indexUnavailable) notices.push("게임 아이템 색인 로드 실패");
        status([`상품 ${result.found}개 가져옴 · 게임 아이템 연결 ${result.linked ?? 0}개`, ...notices].join(" · "));
    } catch (error) {
        if (run.signal.aborted) status("가져오기를 중지했습니다. 이미 저장된 항목은 유지됩니다.");
        else status(error.message, true);
    } finally {
        catalogRun = null;
        catalogRefresh.disabled = false;
        catalogStop.parentElement.hidden = true;
        element("restore").disabled = false;
    }
};
catalogStop.onclick = () => catalogRun?.abort();
window.addEventListener("pagehide", () => catalogRun?.abort());

function renderBundle(row, id, product) {
    const toggle = document.createElement("button");
    const parts = document.createElement("div");
    toggle.className = "sets";
    toggle.textContent = `세트 ${product.count}/${product.total}`;
    toggle.title = bundleDescription(product);
    toggle.dataset.key = "sets-" + id;
    parts.className = "bundle";
    parts.id = "parts-" + id;
    toggle.setAttribute("aria-controls", parts.id);
    const show = open => {
        parts.hidden = !open;
        toggle.setAttribute("aria-expanded", open);
    };
    show(expanded.has(id));
    toggle.onclick = () => {
        if (!expanded.delete(id)) expanded.add(id);
        show(expanded.has(id));
    };
    for (const part of product.parts) {
        const label = parts.appendChild(document.createElement("label"));
        const check = label.appendChild(document.createElement("input"));
        check.type = "checkbox";
        check.checked = part.checked === true;
        check.disabled = part.item === null;
        check.dataset.key = id + "-" + part.item;
        check.onchange = () => {
            check.disabled = true;
            void perform({ action: "item", profile: state.active, productId: id, id: part.item,
                name: part.name, owned: check.checked });
        };
        label.append(part.name);
        label.appendChild(document.createElement("small")).textContent = partState(part);
    }
    parts.appendChild(document.createElement("p")).textContent = bundleHint(product);
    row.append(toggle, parts);
}

function renderRows() {
    if (view === "tools") return;
    const current = state.profiles[state.active];
    const itemsView = view === "items";
    const entries = itemsView ? Object.entries(current.items) : filter === "excluded" ? products : scoped();
    element("product-filter").hidden = itemsView;
    catalogRefresh.hidden = itemsView;
    element("catalog-hint").hidden = itemsView || Boolean(catalogRun) || Object.keys(state.catalog ?? {}).length > 0;
    search.placeholder = itemsView ? "아이템 이름 또는 ID 검색" : "상품·구성품 이름 또는 ID 검색";
    const query = search.value.replace(/\s+/g, "").toLocaleLowerCase("ko");
    const matchesText = name => name.replace(/\s+/g, "").toLocaleLowerCase("ko").includes(query);
    const matches = entries.filter(([id, name, product]) =>
        (itemsView || (filter === "all" ? !product.exception : group(product) === filter)) &&
        (id.includes(query) || matchesText(name) ||
            product?.parts.some(part => matchesText(part.name) || String(part.item ?? "").includes(query))))
        .sort((a, b) => a[1].localeCompare(b[1], "ko") || Number(a[0]) - Number(b[0]));
    const pages = Math.max(1, Math.ceil(matches.length / pageSize));
    page = Math.min(page, pages - 1);
    const focusedId = rows.contains(document.activeElement) ? document.activeElement.dataset.key : null;
    rows.replaceChildren();
    for (const [raw, name, product] of matches.slice(page * pageSize, (page + 1) * pageSize)) {
        const id = Number(raw);
        const row = rows.appendChild(document.createElement("li"));
        row.className = itemsView ? "owned" : group(product);
        const label = name || `${itemsView ? "아이템" : "상품"} #${id}`;
        const fixed = product?.exception || product?.unresolved;
        const control = row.appendChild(document.createElement(fixed ? "div" : "label"));
        control.className = "check";
        if (!product?.exception) {
            const checkbox = control.appendChild(document.createElement("input"));
            checkbox.type = "checkbox";
            checkbox.className = "gem";
            checkbox.disabled = Boolean(fixed);
            checkbox.checked = itemsView || product.owned;
            checkbox.indeterminate = Boolean(product?.partial && !product.owned);
            checkbox.dataset.key = raw;
            checkbox.setAttribute("aria-label", label + (product?.bundle ? " 구성품 전체 보유" : " 보유"));
            checkbox.onchange = () => {
                checkbox.disabled = true;
                void perform({ action: itemsView ? "item" : "product", profile: state.active, id, name, owned: checkbox.checked });
            };
        }
        control.appendChild(document.createElement("span")).textContent = label;
        if (product?.bundle) control.title = bundleHint(product);
        const note = document.createElement("small");
        row.append(note);
        note.textContent = itemsView ? "" : product.exception ? "제외" : product.owned ? "보유 중" : product.partial ? "일부 보유"
            : product.unresolved ? "구성 미확인" : product.total ? "미체크" : "아이템 미연결";
        if (product?.exception) note.title = "보유 표시와 숨기기를 적용하지 않습니다.";
        if (!itemsView) {
            const type = row.appendChild(document.createElement("span"));
            type.className = "type";
            type.textContent = product.exception ? filterExceptionLabels[product.exception] : productCategory(id);
        }
        const number = row.appendChild(document.createElement(itemsView ? "span" : "a"));
        number.className = "number";
        number.textContent = raw;
        if (!itemsView) {
            number.href = `https://www.ff14.co.kr/shop/home/detail/${id}`;
            number.target = "_blank";
            number.rel = "noreferrer";
            number.title = "크리스탈샵에서 보기";
            number.setAttribute("aria-label", `${label} 상점에서 보기`);
        }
        if (product?.bundle) renderBundle(row, id, product);
    }
    if (focusedId) rows.querySelector(`[data-key="${CSS.escape(focusedId)}"]`)?.focus({ preventScroll: true });
    if (matches.length === 0) {
        const cell = rows.appendChild(document.createElement("li"));
        cell.className = "empty";
        cell.textContent = !entries.length ? "보유 아이템이 없습니다. 달라무드 JSON을 가져오거나 상품을 체크하세요." : "일치하는 항목이 없습니다.";
    }
    element("page").textContent = `${matches.length.toLocaleString("ko")}개 · ${page + 1}/${pages}`;
    element("prev").disabled = page === 0;
    element("next").disabled = page + 1 >= pages;
}

function chooseFile(action) {
    fileAction = action;
    pendingBackup = null;
    restoreConfirm.close();
    fileInput.value = "";
    fileInput.click();
}

fileInput.onchange = async () => {
    const file = fileInput.files[0];
    if (!file) return;
    const action = fileAction;
    try {
        if (file.size > 10 * 1024 * 1024) throw new Error("10MB 이하의 JSON 파일을 선택하세요.");
        const data = JSON.parse(await file.text());
        if (action === "import") {
            const snapshot = readGameExport(data);
            const sameProfile = snapshot.character === state.active;
            if (await perform({ action: "import", file: data }, result =>
                `${snapshot.character} · 파일 ${result.count.toLocaleString("ko")}개 · 새로 추가 ${result.added.toLocaleString("ko")}개 · 기존 항목 유지`)) {
                if (sameProfile && view !== "tools") { page = 0; renderRows(); }
                else switchView("products");
            }
        } else {
            const backup = readBackup(data);
            pendingBackup = data;
            element("restore-summary").textContent =
                `보유 목록 ${Object.keys(backup.profiles).length}개와 상품 연결을 복원합니다. 현재 데이터는 이 백업으로 교체됩니다.`;
            restoreConfirm.showModal();
            status("");
        }
    } catch (error) { status(error.message, true); }
};

element("import").onclick = () => chooseFile("import");
element("restore").onclick = () => chooseFile("restore");
element("cancel").onclick = () => { pendingBackup = null; restoreConfirm.close(); };
restoreConfirm.onclose = () => { pendingBackup = null; };
element("replace").onclick = async () => {
    if (!pendingBackup) return;
    const backup = pendingBackup;
    restoreConfirm.close();
    if (await perform({ action: "restore", file: backup }, "백업을 복원했습니다.")) switchView("products");
};
element("backup").onclick = async () => {
    try {
        const saved = await chrome.storage.local.get(ownershipKey);
        const backup = { format: "duckbill-crystal-shop-backup", version: 1, exportedAt: new Date().toISOString(),
            state: saved[ownershipKey] ?? initialOwnership() };
        const url = URL.createObjectURL(new Blob([JSON.stringify(backup)], { type: "application/json" }));
        const link = document.createElement("a");
        link.href = url;
        link.download = `duckbill-crystal-shop-${backup.exportedAt.slice(0, 10)}.json`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 30000);
    } catch (error) { status(error.message, true); }
};

profile.onchange = () => { page = 0; void perform({ action: "profile", label: profile.value }); };

element("refresh-shop-lists").onclick = async event => {
    const button = event.currentTarget;
    button.disabled = true;
    try {
        const { count, failed } = await request({ action: "refresh-shop-lists" });
        if (failed) status(`적용 ${count}개 · 적용 실패 ${failed}개`, true);
        else status(count ? `열린 상점 목록 ${count}개에 적용했습니다.` : "적용할 상점 목록 탭이 없습니다.");
    } catch (error) {
        status(error.message, true);
    } finally {
        button.disabled = false;
    }
};
search.oninput = () => { page = 0; renderRows(); };
element("prev").onclick = () => { page--; renderRows(); element("collection").scrollIntoView(); };
element("next").onclick = () => { page++; renderRows(); element("collection").scrollIntoView(); };
element("profile-name").oninput = event => event.target.setCustomValidity("");
element("profile-form").onsubmit = async event => {
    event.preventDefault();
    const name = element("profile-name");
    const label = name.value.trim();
    name.setCustomValidity(!validLabel(label) ? "이름을 확인하세요." : has(state.profiles, label) ? "이미 있는 목록입니다." : "");
    if (!name.reportValidity()) return;
    create.close();
    if (await perform({ action: "profile", label })) { name.value = ""; switchView("products"); }
};
element("mapping-id").onchange = () => {
    const mapping = productMapping(state, Number(element("mapping-id").value));
    element("mapping-name").value = mapping?.name ?? "";
    element("mapping-items").value = mapping?.items.join(", ") ?? "";
};
element("mapping-form").onsubmit = event => {
    event.preventDefault();
    const mapping = { name: element("mapping-name").value,
        items: element("mapping-items").value.trim().split(/[\s,]+/).map(Number) };
    void perform({ action: "mapping", id: Number(element("mapping-id").value), mapping }, "상품 연결을 저장했습니다.");
};
element("mapping-remove").onclick = () => void perform(
    { action: "mapping", id: Number(element("mapping-id").value), mapping: null }, "직접 추가한 연결을 해제했습니다.");

chrome.storage.onChanged.addListener((changes, area) => {
    if (area !== "local" || !changes[ownershipKey]) return;
    state = changes[ownershipKey].newValue ?? initialOwnership();
    render();
});
chrome.storage.local.get(ownershipKey).then(saved => {
    state = saved[ownershipKey] ?? initialOwnership();
    render();
}).catch(error => status(error.message, true));
