const activeBuildKey = "pc-builder-ph:active-build:v1";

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
