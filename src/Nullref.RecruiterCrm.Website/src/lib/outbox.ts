/**
 * "LogOnly" is the sender that records a message and sends nothing (the default). Any other provider
 * name means the message was handed to a real provider.
 */
export function isLogOnly(provider: string | null | undefined): boolean {
  return !provider || provider.toLowerCase().replace(/[^a-z]/g, '') === 'logonly'
}
