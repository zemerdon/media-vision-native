/** Presentation only; the update engine still receives exact versions. */
export default function formatAppVersion(version: string): string {
  return version.replace(/^(v?\d+\.\d+\.\d+)\.0(?=$|[-+])/, '$1');
}
