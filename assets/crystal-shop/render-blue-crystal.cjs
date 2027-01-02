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

const jewel = require("./mother-crystal.cjs");
const hero = require("./platypus.cjs");
const crystal = require("./crystal-icon.cjs");

async function build() {
    fs.writeFileSync(path.join(output, "mascot.svg"), hero(documentSvg, jewel).replace(/\n\s*/g, "\n") + "\n");
    const images = {};
    for (const size of sizes) {
        const master = size === 320 ? hero(documentSvg, jewel) :
            crystal(documentSvg, size);
        const src = Buffer.from(master);
        const png = await sharp(src, {density: 288}).resize(size, size).png().toBuffer();
        const info = await sharp(png).metadata();
        if (!info.hasAlpha || info.width !== size || info.height !== size) throw Error("Invalid icon " + size);
        images[size] = png;
        if (size !== 320) fs.writeFileSync(path.join(output, size + ".png"), png);
    }
    const layers = [];
    for (const [i, color] of ["#f7faf9", "#22262a", "#17508a"].entries()) {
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
        .composite(layers).png().toFile(path.join(__dirname, "blue-crystal-preview.png"));
}
build().catch(error => { console.error(error); process.exitCode = 1; });
