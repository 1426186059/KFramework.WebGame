export function setItem(e,t){localStorage.setItem(e,t??"")}export function getItem(e){return localStorage.getItem(e)??""}export function removeItem(e){localStorage.removeItem(e)}export function clear(){localStorage.clear()}
}
export function removeItem(key) {
    localStorage.removeItem(key);
}
export function clear() {
    localStorage.clear();
}
