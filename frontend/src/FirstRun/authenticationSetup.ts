export const isLocalNoneAllowed = (required?: string) =>
  required === 'disabledForLocalAddresses';

export const isAuthenticationSelectionValid = (
  method?: string,
  required?: string
) => Boolean(method) && (method !== 'none' || isLocalNoneAllowed(required));

export const needsAuthenticationSetup = (
  authentication?: string,
  authenticationSetupRequired?: boolean
) => authenticationSetupRequired ?? authentication === 'none';
