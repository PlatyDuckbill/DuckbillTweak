"use strict";

// Toolbar crystal: flat facets lit from the upper left. 16-24px keeps six large facets.
const shape = "M64 3L103 45L99 82L64 125L29 82L25 45Z";
module.exports = function crystal(documentSvg, size) {
    const small = size <= 24;
    const facets = small ? [
        ["#effcff", "64,3 82,48 46,48"], ["#9be9ff", "64,3 46,48 25,45"], ["#2f9bf4", "64,3 103,45 82,48"],
        ["#63d2ff", "25,45 46,48 64,125 29,82"], ["#c4f4ff", "46,48 82,48 64,125"], ["#1552c9", "82,48 103,45 99,82 64,125"],
    ] : [
        ["#f4fdff", "64,3 80,49 48,49"], ["#a5ebff", "64,3 48,49 25,45"], ["#3aa6f7", "64,3 103,45 80,49"],
        ["#5dceff", "25,45 48,49 50,83 29,82"], ["#c9f5ff", "48,49 80,49 78,83 50,83"], ["#1a63dc", "80,49 103,45 99,82 78,83"],
        ["#2a93ef", "29,82 50,83 64,125"], ["#74d6ff", "50,83 78,83 64,125"], ["#1142ad", "78,83 99,82 64,125"],
        ["#ffffff", "48,49 66,49 50,77"],
    ];
    return documentSvg(size === 128 ? "-8 -8 144 144" : "0 0 128 128",
        facets.map(([fill, points]) => `<polygon points="${points}" fill="${fill}" stroke="${fill}" stroke-width=".8"/>`).join("") +
        `<path d="${shape}" fill="none" stroke="#0c2f86" stroke-width="${small ? 9 : size <= 48 ? 6 : 4.5}"/>`);
};
