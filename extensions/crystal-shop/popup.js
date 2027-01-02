"use strict";

const profile = document.getElementById("profile");
const error = document.getElementById("error");
function render(state) {
    fillProfiles(profile, state);
    showMode(state.mode);
    showProgress(productEntries(state));
}
async function refresh() {
    const saved = await chrome.storage.local.get(ownershipKey);
    render(saved[ownershipKey] ?? initialOwnership());
}
async function update(message) {
    error.textContent = "";
    try {
        await request(message);
    } catch (ex) {
        error.textContent = ex.message;
        await refresh();
    }
}
for (const button of modeButtons) button.onclick = () => update({ action: "mode", mode: button.dataset.mode });
profile.onchange = () => update({ action: "profile", label: profile.value });
document.getElementById("manage").onclick = () => chrome.runtime.openOptionsPage();
chrome.storage.onChanged.addListener((changes, area) => {
    if (area === "local" && changes[ownershipKey]) render(changes[ownershipKey].newValue ?? initialOwnership());
});
refresh().catch(ex => { error.textContent = ex.message; });
