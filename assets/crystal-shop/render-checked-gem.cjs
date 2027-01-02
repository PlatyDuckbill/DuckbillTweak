// Original vector masters for Duckbill Crystal Shop. Run with Node and sharp.
"use strict";
const fs = require("node:fs");
const path = require("node:path");
const sharp = require("sharp");
const output = path.resolve(__dirname, "../../extensions/crystal-shop/icons");
const sizes = [16, 24, 32, 48, 64, 128, 320];

const documentSvg = (view, body) =>
    '<svg xmlns="http://www.w3.org/2000/svg" width="320" height="320" viewBox="' + view +
    '" stroke-linecap="round" stroke-linejoin="round">' + body + "</svg>";

function jewel(small) {
    const cut = "M28 15H100Q104 15 107 19L124 45Q126 48 123 52L69 114Q64 120 59 114L5 52Q2 48 4 45L21 19Q24 15 28 15Z";
    const check = small ? "M39 61L56 78L89 45" : "M40 59L56 75L88 43";
    return `
    <defs>
      <linearGradient id="under" x1="0" y1="0" x2=".8" y2="1">
        <stop stop-color="#18cf9f"/><stop offset="1" stop-color="#00645a"/>
      </linearGradient>
      <linearGradient id="table" x1=".2" y1="0" x2=".7" y2="1">
        <stop stop-color="#07886b"/><stop offset="1" stop-color="#01554d"/>
      </linearGradient>
      <linearGradient id="shine" x1="0" y1="0" x2="1" y2=".8">
        <stop stop-color="#d6fff0"/><stop offset="1" stop-color="#61edbe"/>
      </linearGradient>
      <clipPath id="cut"><path d="${cut}"/></clipPath>
    </defs>
    <g clip-path="url(#cut)">
      <rect width="128" height="128" fill="url(#under)"/>
      <path fill="#24e6ad" d="M0 49L26 14H103L128 49Z"/>
      <path fill="#5ceeb5" d="M0 48H34L64 121Z"/>
      <path fill="#0baf8e" d="M128 48H94L64 121Z"/>
      <path fill="#a3fdd4" d="M25 13L47 32L0 49Z"/>
      <path fill="#00c293" d="M103 13L81 32L128 49Z"/>
      <path fill="url(#shine)" d="M25 13L47 32H81L103 13Z"/>
      <path fill="#66efaf" d="M47 32L64 13L81 32Z"/>
      <path fill="url(#table)" d="M47 31H81L99 48L64 120L29 48Z"/>
      ${small ? "" : `
      <path fill="#064e45" opacity=".42" d="M29 48H99L64 119Z"/>
      <path fill="#a7ffdd" opacity=".6" d="M0 48H29L15 62Z"/>
      <path fill="#00a277" d="M99 48H128L104 74Z"/>
      <path fill="#0cba91" d="M29 48L48 101L64 119Z"/>
      <path fill="#1cd79f" d="M99 48L64 119L85 92Z"/>
      <path d="M29 48L47 31H81" stroke="#eafffb" stroke-width="1.7" fill="none"/>
      <path d="M13 43L27 22H43" stroke="#fff" stroke-width="4" fill="none"/>`}
    </g>
    <path d="${cut}" stroke="#0a3936" stroke-width="${small ? 8 : 6}" fill="none"/>
    <path d="${check}" stroke="#053e37" stroke-width="${small ? 24 : 17}" opacity=".55" fill="none" transform="translate(0 2)"/>
    <path d="${check}" stroke="#fff" stroke-width="${small ? 17 : 12}" fill="none"/>`;
}

function hero() {
    return documentSvg("-9 8 338 338", `
    <defs>
      <linearGradient id="coat" x1=".25" y1="0" x2=".65" y2="1">
        <stop stop-color="#e2b283"/><stop offset="1" stop-color="#bf875e"/>
      </linearGradient>
      <linearGradient id="bill" x1=".5" y1="0" x2=".5" y2="1">
        <stop stop-color="#96715f"/><stop offset="1" stop-color="#704835"/>
      </linearGradient>
      <path id="fur" d="M45 185Q59 165 61 122C64 58 108 26 166 26C231 26 272 72 271 137Q270 167 280 195C297 244 261 286 202 293H102C50 287 19 228 45 185Z"/>
      <clipPath id="silhouette"><use href="#fur"/></clipPath>
      <path id="paw" d="M0 3C-15 -6 -32 2 -34 24C-36 45 -24 54 -15 49C-8 60 5 58 10 50C22 56 34 44 33 26C32 12 18 -2 0 3Z"/>
    </defs>
    <g fill="#f7be44" stroke="#995b19" stroke-width="2.5">
      <path d="M41 47Q44 67 61 68Q44 72 41 91Q38 72 21 68Q38 66 41 47Z"/>
      <path d="M279 24Q281 40 295 42Q281 44 279 60Q276 44 263 42Q276 40 279 24Z"/>
    </g>
    <g stroke="#432c22" stroke-width="7">
      <path d="M230 247Q269 150 300 194C331 237 280 288 220 286Z" fill="#936143"/>
      <use href="#fur" fill="url(#coat)" stroke="none"/>
      <g clip-path="url(#silhouette)" stroke="none">
        <path fill="#f6ca9e" d="M53 141Q91 17 204 35L204 6L54 13Z"/>
        <path fill="#fcebd7" d="M94 137C102 111 138 109 149 110C177 110 213 102 226 129Q230 136 240 147Q252 164 238 185Q219 206 231 232L251 298H34L80 208Q88 199 77 181Q62 159 94 137Z"/>
        <ellipse cx="91" cy="147" rx="13" ry="7" fill="#eb977b" opacity=".75"/>
        <ellipse cx="222" cy="147" rx="15" ry="7" fill="#eb977b" opacity=".75"/>
      </g>
      <use href="#fur" fill="none"/>
    </g>
    <g fill="#37241c">
      <ellipse cx="102" cy="113" rx="10" ry="13"/>
      <ellipse cx="210" cy="113" rx="11" ry="13"/>
      <path d="M97 105Q91 106 87 102Q90 110 97 112ZM214 106Q221 106 225 102Q224 110 215 111Z"/>
      <g fill="#fff">
        <circle cx="99" cy="109" r="3.3"/><circle cx="206" cy="109" r="3.6"/>
      </g>
    </g>
    <g stroke="#432c22" stroke-width="6">
      <path fill="#c7947e" d="M105 147Q149 181 203 148L194 136H113Z"/>
      <path fill="url(#bill)" d="M105 135Q122 133 132 118C143 102 165 101 176 118Q186 132 202 135Q222 141 204 150Q198 151 188 149Q179 147 165 151Q152 155 139 151Q118 146 106 150C90 152 89 139 105 135Z"/>
    </g>
    <g fill="#432c22">
      <ellipse cx="143" cy="123" rx="3.3" ry="2.6"/>
      <ellipse cx="163" cy="123" rx="3.3" ry="2.6"/>
    </g>
    <path d="M105 142Q123 138 129 132" stroke="#c79983" stroke-width="4" fill="none"/>
    <g transform="translate(70,157) scale(1.34)">${jewel(false)}</g>
    <g fill="#966749" stroke="#432c22" stroke-width="6.8">
      <g transform="translate(76,176) rotate(34) scale(.96)">
        <use href="#paw"/><path d="M-15 49L-16 38M10 50L10 39" fill="none"/>
      </g>
      <g transform="translate(233,176) rotate(-34) scale(.96)">
        <use href="#paw"/><path d="M-15 49L-16 38M10 50L10 39" fill="none"/>
      </g>
    </g>`);
}

async function build() {
    const images = {};
    for (const size of sizes) {
        const master = size === 320 ? hero() :
            documentSvg(size === 128 ? "-12 -12 152 152" : "0 0 128 128", jewel(size <= 24));
        const src = Buffer.from(master);
        const png = await sharp(src, {density: 288}).resize(size, size).png().toBuffer();
        const info = await sharp(png).metadata();
        if (!info.hasAlpha || info.width !== size || info.height !== size) throw Error("Invalid icon " + size);
        images[size] = png;
        fs.writeFileSync(path.join(output, size + ".png"), png);
    }
    const layers = [];
    for (const [i, color] of ["#f7faf9", "#22262a", "#ccf1df"].entries()) {
        const top = i * 190;
        layers.push({ input: { create: {width:810,height:190,channels:4,background:color} },left:0,top });
        let x = 22;
        for (const s of sizes) {
            const width = s === 320 ? 170 : s;
            const input = s === 320 ? await sharp(images[s]).resize(width).png().toBuffer() : images[s];
            layers.push({input, left:x, top:top+95-width/2});
            x += width + 26;
        }
        const zoom = await sharp(images[16]).resize(120,120,{kernel:"nearest"}).png().toBuffer();
        layers.push({input:zoom, left:665, top:top+35});
    }
    await sharp({create:{width:810,height:570,channels:4,background:"white"}})
        .composite(layers).png().toFile(path.join(__dirname, "checked-gem-preview.png"));
}
build().catch(error => { console.error(error); process.exitCode = 1; });
