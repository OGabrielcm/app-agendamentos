export function parseAuthRoute(hash: string) {
  const [path = "", query = ""] = hash.replace(/^#\/?/, "").split("?", 2);
  const parameters = new URLSearchParams(query);
  return {
    path,
    source: parameters.get("source") || "",
    token: parameters.get("token") || "",
  };
}
