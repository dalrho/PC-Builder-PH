const activeBuildKey = "pc-builder-ph:active-build:v1";
const comparedBuildsKey = "pc-builder-ph:compared-builds:v1";

export function loadActiveBuild() {
    const value = sessionStorage.getItem(activeBuildKey);
    let parsed = {};
    try {
        parsed = value ? JSON.parse(value) : {};
    } catch {
        return {};
    }

    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed))
        return {};
    return Object.fromEntries(
        Object.entries(parsed).filter(([slot, id]) =>
            typeof slot === "string" && typeof id === "string"));
}

export function saveActiveBuild(partIds) {
    sessionStorage.setItem(activeBuildKey, JSON.stringify(partIds));
}

export function loadComparedBuilds() {
    const value = sessionStorage.getItem(comparedBuildsKey);
    try {
        const parsed = value ? JSON.parse(value) : [];
        return Array.isArray(parsed) ? parsed.slice(0, 3) : [];
    } catch {
        return [];
    }
}

export function saveComparedBuilds(builds) {
    sessionStorage.setItem(comparedBuildsKey, JSON.stringify(builds.slice(0, 3)));
}

export async function copyText(text) {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        return false;
    }
}

export function downloadText(fileName, text) {
    const blob = new Blob([text], { type: "text/plain;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
}
