"use strict";

// Original faceted glyph. The two floating splinters are omitted at toolbar scale and while held.
module.exports = function jewel(small, held = false) {
    const shape = small ? "M64 5 105 51 101 82 64 123 27 82 23 51Z"
        : "M64 4 99 52 94 85 64 124 31 83 29 56Z";
    return `
    <defs>
      <linearGradient id="ice" x1="0" y1="0" x2="0.15" y2="1">
        <stop stop-color="#ecffff"/><stop offset=".38" stop-color="#72f4ff"/>
        <stop offset=".72" stop-color="#16adff"/><stop offset="1" stop-color="#2646b8"/>
      </linearGradient>
      <linearGradient id="blue" x1="0" y1="0" x2=".25" y2="1">
        <stop stop-color="#2e68c9"/><stop offset=".45" stop-color="#0a9bf8"/>
        <stop offset="1" stop-color="#273aa3"/>
      </linearGradient>
      <linearGradient id="core" x1=".5" y1="0" x2=".5" y2="1">
        <stop stop-color="#39dafb"/><stop offset=".46" stop-color="#efffff"/>
        <stop offset=".63" stop-color="#fff"/><stop offset="1" stop-color="#11c6ff"/>
      </linearGradient>
      <clipPath id="crystal"><path d="${shape}"/></clipPath>
    </defs>
    <g clip-path="url(#crystal)">
      <path fill="url(#ice)" d="M16 0h96v128H16z"/>
      <path fill="#2193e4" d="M16 65L64 3 45 57Z"/>
      <path fill="url(#blue)" d="M64 2L112 50 107 88 64 128 79 63Z"/>
      <path fill="#77f5ff" d="M65 5L108 48 80 59Z"/>
      <path fill="#1849ac" d="M19 77L52 86 65 130Z"/>
      <path fill="#42d4ff" d="M65 128L80 63 103 83Z"/>
      <path fill="#0d67ca" d="M44 56L62 116 21 82Z"/>
      <path fill="#4eeaff" d="M25 59L45 54 53 87 26 82Z"/>
      <path fill="url(#core)" d="M64 15L83 66 64 115 43 62Z"/>
      <path fill="white" d="M64 13L53 58 34 56 51 48Z"/>
      ${small ? '<path fill="#fff" d="M64 29L74 66 62 100 54 66Z"/>' : `
      <path fill="#89f6ff" d="M64 6L79 34 72 41Z"/>
      <path fill="#0a73ca" d="M73 38L98 52 83 63Z"/>
      <path fill="#00bbfc" d="M31 52L43 41 45 60Z"/>
      <path fill="#b0feff" d="M32 81L47 73 51 87Z"/>
      <path fill="#075abe" d="M99 51L78 74 92 86Z"/>
      <path fill="#38c8fa" d="M79 74L80 58 92 60Z"/>
      <path fill="#b6ffff" d="M63 123L78 78 81 96Z"/>
      <path fill="#517ff4" d="M49 105L42 88 58 104Z"/>
      <path fill="#1434a1" d="M63 123L55 92 72 107Z"/>
      <path fill="#03a7eb" d="M63 123L64 100 74 87Z"/>
      <path d="M39 44L63 9 46 55 33 82M64 118L80 80 94 66M36 85L52 89 61 110" stroke="#edffff" stroke-width="2" fill="none"/>
      <path fill="white" d="M64 25Q67 59 72 61L89 65 73 69Q67 70 63 98Q61 70 54 68L37 65 55 61Q62 58 64 25Z"/>
      `}
    </g>
    <path d="${shape}" fill="none" stroke="#10345f" stroke-width="${small ? 8 : 4.4}"/>
    ${small ? "" : `
    ${held ? "" : `<g stroke="#10345f" stroke-width="3">
      <path fill="url(#ice)" d="M12 38L22 47 20 72 11 56Z"/>
      <path fill="url(#ice)" d="M119 52L116 72 102 92 108 64Z"/>
    </g>
    <path d="M25 21L32 27 28 34 23 27ZM99 23L104 30 100 39 94 32Z" fill="#43d7fa" stroke="#104282" stroke-width="2"/>`}
    `}`;
};
