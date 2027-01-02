"use strict";

// Shared by the toolbar popup and the full list.
const modeButtons = document.querySelectorAll("[data-mode]");
function showMode(mode) {
    for (const button of modeButtons) button.setAttribute("aria-pressed", button.dataset.mode === mode);
}
function productEntries(state) {
    const direct = Object.entries(state.profiles[state.active].products)
        .map(([id, name]) => [id, productMapping(state, id) ?? { name }]);
    return Object.entries({ ...state.catalog, ...crystalCatalog, ...state.mappings, ...Object.fromEntries(direct) })
        .map(([id, mapping]) => [id, mapping.name, productStatus(state, Number(id))]);
}
function fillProfiles(select, state) {
    select.replaceChildren(...Object.keys(state.profiles).sort((a, b) => a.localeCompare(b, "ko"))
        .map(label => new Option(label, label)));
    select.value = state.active;
}
function ownedTotals(products) {
    const counted = products.filter(([, , product]) => !product.exception);
    return [counted.filter(([, , product]) => product.owned).length, counted.length];
}
function showProgress(products) {
    const [owned, total] = ownedTotals(products);
    const bar = document.getElementById("owned-bar");
    bar.max = Math.max(1, total);
    bar.value = owned;
    document.getElementById("owned-count").textContent = owned.toLocaleString("ko");
    document.getElementById("owned-total").textContent = `/ ${total.toLocaleString("ko")}개 보유`;
}

// Pages are read from disk but the worker keeps its old code until the extension reloads.
// An older worker ignores requests it does not know, so no reply at all means the two differ.
document.getElementById("reload").onclick = () => chrome.runtime.reload();
async function request(message) {
    const reply = await chrome.runtime.sendMessage(message);
    if (reply === undefined) {
        document.getElementById("stale").hidden = false;
        throw new Error("");
    }
    if (!reply.ok) throw new Error(reply.error ?? "설정을 저장하지 못했습니다.");
    return reply;
}
