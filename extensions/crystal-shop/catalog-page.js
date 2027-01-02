"use strict";

const crystalShopOrigin = "https://www.ff14.co.kr";
const crystalShopRoot = crystalShopOrigin + "/shop/";
const crystalScanHash = "#dbtw-catalog-scan";
const categoryPath = /^\/shop\/item\/(?:(?:use|service|costume|item)(?:_sub\d+)?|MainCategory\/\d+\/\d+)\/?$/i;
const paginationKeys = new Set(["page", "pageno", "pageindex", "pagenum", "pagecurrent", "currentpage"]);
const catalogPause = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));

function requestCrystalPage(list) {
    if (list.dataset.dbtwPagination !== "ready") return Promise.resolve("unsupported");
    return new Promise(resolve => {
        const finish = result => {
            clearTimeout(timeout);
            document.removeEventListener("dbtw-crystal-page-result", onResult);
            resolve(result);
        };
        const onResult = event => finish(event.detail);
        const timeout = setTimeout(() => finish("error"), 11000);
        document.addEventListener("dbtw-crystal-page-result", onResult);
        document.dispatchEvent(new Event("dbtw-crystal-next-page"));
    });
}

function catalogCategory(value, base = crystalShopRoot) {
    try {
        const url = new URL(value, base);
        if (url.origin !== crystalShopOrigin || url.username || url.password || !categoryPath.test(url.pathname)) return null;
        for (const [key, page] of url.searchParams)
            if (!paginationKeys.has(key.toLowerCase()) || !/^[1-9]\d{0,2}$/.test(page)) return null;
        url.hash = "";
        return url.href;
    } catch { return null; }
}

// Listing cards print "category · event" above the product name.
function listedCategory(link) {
    const name = link.querySelector("em")?.textContent.split("·")[0].replace(/\s+/g, " ").trim();
    return validCategory(name) ? name : undefined;
}

function listProductLinks(root, base, products, categories, listedException = null) {
    for (const link of root.querySelectorAll("a[href]")) {
        const href = link.getAttribute("href");
        const category = catalogCategory(href, base);
        if (category) categories.add(category);
        let id;
        try { id = productId(new URL(href, base)); }
        catch { continue; }
        if (id === null) continue;
        const label = link.querySelector("cite, .tit, .title, .name, strong")?.textContent
            || link.textContent.split(/\d[\d,]*\s*크리스탈/)[0].trim() || `상품 #${id}`;
        const name = label.replace(/\s+/g, " ").trim().slice(0, 200);
        const exception = listedException ?? knownFilterExceptions[id] ?? namedFilterException(name) ??
            namedFilterException(link.textContent);
        const seen = products.get(id);
        const group = seen?.[2] ?? listedCategory(link);
        if (name && (!seen || (!seen[1] && exception))) products.set(id, [name, exception, group]);
        else if (seen && group) seen[2] = group;
    }
}

async function captureCrystalListing(expected) {
    const root = expected === crystalShopRoot && /^\/shop(?:\/home(?:\/index)?)?\/?$/i.test(location.pathname);
    if (location.origin !== crystalShopOrigin || (!root && location.href !== expected && catalogCategory(location.href) !== expected))
        throw new Error("예상한 공개 카테고리를 열지 못했습니다.");
    const products = new Map();
    const categories = new Set();
    listProductLinks(document, location.href, products, categories);
    if (!catalogCategory(location.href))
        return { products: catalogListingRows(products), categories: [...categories], unconfirmed: false };

    const declaredList = document.getElementById("item_li");
    const list = declaredList ?? document;
    products.clear();
    const start = Date.now();
    let nativeResult;
    if (declaredList?.dataset.dbtwPagination === "ready") {
        for (let round = 0; round < 80 && Date.now() - start < 90000; round++) {
            listProductLinks(list, location.href, products, categories, categoryFilterException(location.pathname));
            nativeResult = await requestCrystalPage(declaredList);
            if (nativeResult === "end") break;
            if (!["loaded", "busy"].includes(nativeResult)) break;
            await catalogPause(300);
        }
        listProductLinks(list, location.href, products, categories, categoryFilterException(location.pathname));
        if (nativeResult !== "unsupported") {
            return { products: catalogListingRows(products), categories: [...categories], unconfirmed: nativeResult !== "end" };
        }
    }
    let stable = 0;
    let rounds = 0;
    // Some categories add another batch only when their visible list reaches the bottom.
    while (stable < 3 && rounds < 80 && Date.now() - start < 90000) {
        rounds++;
        const count = products.size;
        if (stable > 0 && products.size >= 20) {
            window.scrollBy({ top: -320, behavior: "instant" });
            await catalogPause(80);
        }
        window.scrollTo({ top: document.scrollingElement.scrollHeight, behavior: "instant" });
        await catalogPause(650);
        listProductLinks(list, location.href, products, categories,
            declaredList ? categoryFilterException(location.pathname) : null);
        stable = products.size === count ? stable + 1 : 0;
    }
    listProductLinks(document, location.href, new Map(), categories);
    const hasPagination = [...categories].some(address => {
        const next = new URL(address);
        return next.pathname === location.pathname && !!next.search && address !== catalogCategory(location.href);
    });
    return {
        products: catalogListingRows(products),
        categories: [...categories],
        unconfirmed: !declaredList || stable < 3 || (!hasPagination && products.size >= 20 && products.size % 20 === 0),
    };
}

function catalogListingRows(products) {
    return [...products].map(([id, [name, exception, category]]) => [id, name, exception, category]);
}

function crystalComponentNames(page, id) {
    const variants = page.querySelectorAll(".view_detail > [data-relation]");
    if (variants.length !== 1 || variants[0].dataset.relation !== String(id)) return [];
    // Products with a real selection may deliver different sets of items.
    const section = variants[0].parentElement;
    const hasOptions = [...page.querySelectorAll("select:not(:disabled)")].some(select =>
        !select.closest("header, nav, footer") &&
        (section.compareDocumentPosition(select) & Node.DOCUMENT_POSITION_PRECEDING) &&
        [...select.options].filter(option => !option.disabled && option.value.trim()).length > 1);
    if (hasOptions) return [];
    const lists = [...variants[0].querySelectorAll(":scope > ul.list_item")].filter(list =>
        list.previousElementSibling?.matches("h2, h3, h4, h5") &&
        list.previousElementSibling.textContent.trim().replace(/\s+/gu, " ") === "지급 상품 구성");
    if (lists.length !== 1) return [];
    // Tooltip text repeats the item name and contains descriptions, so read only the direct label.
    const names = [...lists[0].children].map(row => row.matches("li")
        ? row.querySelector(":scope > img + span")?.textContent.trim().normalize("NFC") : "");
    return names.length <= 100 && names.every(name => name && name.length <= 200) ? names : [];
}

async function captureCrystalDetail(id) {
    if (!validId(id)) throw new Error("상품 번호를 확인할 수 없습니다.");
    const pageUrl = new URL(location.href);
    if (!isShopUrl(pageUrl)) return null;
    const response = await fetch(new URL("/shop/home/detail/" + id, pageUrl.origin), {
        credentials: "omit", redirect: "error", signal: AbortSignal.timeout(12000),
    });
    if (response.status === 429) return { limited: true };
    if (!response.ok || !response.headers.get("Content-Type")?.includes("text/html")) return null;
    const page = new DOMParser().parseFromString(await response.text(), "text/html");
    const title = page.title.match(/^(.+?)\s*\|\s*크리스탈샵/u)?.[1]?.trim();
    if (!title) return null;
    return { name: title.slice(0, 200), components: crystalComponentNames(page, id) };
}

if (typeof chrome !== "undefined" && chrome.runtime?.onMessage && location.origin === crystalShopOrigin) {
    chrome.runtime.onMessage.addListener((message, sender, respond) => {
        if (sender.id !== chrome.runtime.id) return;
        let request;
        if (message?.action === "scan-public-listing") request = captureCrystalListing(message.url);
        else if (message?.action === "scan-public-detail") request = captureCrystalDetail(message.id);
        else return;
        request.then(result => respond({ result }),
            error => respond({ error: error.message }));
        return true;
    });
}
