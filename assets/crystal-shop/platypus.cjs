"use strict";

// Duckbill family mascot. Leave room below the feet for the banner crop.
// Platypus arms are short: small paws sit at the edge of the body, never across the belly.
const paw = (x, y, turn, scale) => `
    <g transform="translate(${x} ${y}) rotate(${turn}) scale(${scale})" stroke="#402e21" stroke-width="5.2">
      <path fill="url(#darkFur)" d="M10 -16C4 -19 -5 -20 -11 -16C-18 -14 -19 -7 -15 -5C-21 -3 -21 6 -15 7C-19 11 -15 18 -8 17C-2 19 5 18 10 16C21 12 21 -11 10 -16Z"/>
      <path fill="none" stroke-width="3" d="M-15 -5Q-10 -7 -5 -5M-15 7Q-10 5 -5 6"/>
    </g>`;
module.exports = function hero(documentSvg, jewel) {
    return documentSvg("167 136 314 314", `
    <defs>
      <linearGradient id="coat" x1="0" y1="0" x2="1" y2=".9">
        <stop stop-color="#d1b49b"/><stop offset=".6" stop-color="#c0a189"/><stop offset="1" stop-color="#b89378"/>
      </linearGradient>
      <linearGradient id="cream" x1="0" y1=".5" x2="1" y2=".7">
        <stop stop-color="#f9eee7"/><stop offset="1" stop-color="#ead6c9"/>
      </linearGradient>
      <linearGradient id="bill" x1="0" y1="0" x2=".8" y2="1">
        <stop stop-color="#806c65"/><stop offset="1" stop-color="#705d58"/>
      </linearGradient>
      <linearGradient id="darkFur" x1="0" y1=".5" x2="1" y2=".7">
        <stop stop-color="#766159"/><stop offset="1" stop-color="#66534c"/>
      </linearGradient>
      <path id="fur" d="M259 225C264 189 291 162 330 159C377 155 412 188 412 231Q412 250 403 272C423 294 435 332 423 361C413 391 387 404 346 404C288 405 252 383 252 342Q251 315 263 292Q243 258 259 225Z"/>
      <clipPath id="silhouette"><use href="#fur"/></clipPath>
    </defs>

    <!-- Crystal and the far forearm sit behind the body. -->
    <g transform="translate(214 312) rotate(-8) scale(1.06) translate(-64 -66)">${jewel(false, true)}</g>
    <path fill="#b79a84" stroke="#402e21" stroke-width="4.6" d="M274 287Q256 287 242 293L244 314Q258 318 274 316Z"/>
    ${paw(236, 303, -6, .82)}

    <g stroke="#402e21" stroke-width="5">
      <path fill="#917761" d="M389 327C411 299 447 259 467 284C483 305 452 365 398 381Z"/>
      <g fill="url(#darkFur)">
        <path d="M277 383Q255 394 257 402Q258 407 270 405Q277 411 285 409C298 410 303 401 310 396Z"/>
        <path d="M355 397Q344 407 352 412Q358 410 365 414Q374 419 384 412C392 412 399 414 402 409Q405 401 387 390Z"/>
      </g>
      <use href="#fur" fill="url(#coat)" stroke="none"/>
      <g clip-path="url(#silhouette)" stroke="none">
        <path fill="url(#cream)" d="M240 240Q271 227 282 219C292 212 332 217 340 224C351 232 346 238 355 243C371 253 363 262 349 269C329 280 325 295 341 311C365 335 377 370 342 394Q328 404 311 405L248 398Z"/>
      </g>
      <use href="#fur" fill="none"/>
    </g>

    <g fill="#37261b">
      <path d="M269 218C266 213 269 206 273 204Q273 209 274 210Q273 215 269 218Z"/>
      <path d="M326 220C326 214 331 212 336 214Q341 216 346 212Q345 216 340 217C344 224 339 229 334 229C330 229 326 225 326 220Z"/>
      <circle fill="#fff" cx="336" cy="220" r="2.25"/>
    </g>
    <path fill="url(#bill)" d="M232 241C239 233 253 230 265 222C275 215 278 202 294 202C309 202 316 213 322 222C328 232 344 235 349 241C353 246 351 251 344 251C326 251 311 263 293 263C279 263 266 254 244 255Q225 256 232 241Z"/>
    <path fill="#baa196" d="M233 246C250 238 268 247 284 251C306 258 323 241 349 245L347 249C325 249 313 261 293 261C276 261 262 251 235 253Z"/>
    <path fill="none" stroke="#3d2c21" stroke-width="4.7"
        d="M265 222C252 230 238 233 232 241C226 251 236 255 244 254C265 253 278 261 293 261C311 262 326 250 345 249"/>
    <path fill="none" stroke="#514036" stroke-width="2.6" d="M341 249C351 249 355 243 344 238"/>
    <g fill="#37271e">
      <ellipse cx="266" cy="229" rx="2.2" ry="1.8" transform="rotate(-35 266 229)"/>
      <ellipse cx="276" cy="231" rx="3" ry="1.8" transform="rotate(-15 276 231)"/>
    </g>

    <!-- Near paw on the lower edge, with one short crease for the arm. -->
    <path fill="#402e21" d="M262 335.7Q280 331 292 322Q283 337 262 340.3Z"/>
    ${paw(250, 348, -4, .92)}`);
};
