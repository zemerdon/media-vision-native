import React, { createContext, ReactNode, useContext } from 'react';

interface TagApiContextValue {
  path: string;
  apiRoot?: string;
}

const TagApiContext = createContext<TagApiContextValue>({
  path: '/tag',
});

interface TagApiProviderProps {
  path: string;
  apiRoot?: string;
  children: ReactNode;
}

export function TagApiProvider({
  path,
  apiRoot,
  children,
}: TagApiProviderProps) {
  return (
    <TagApiContext.Provider value={{ path, apiRoot }}>
      {children}
    </TagApiContext.Provider>
  );
}

export function useTagApi() {
  return useContext(TagApiContext);
}

export function useTagApiPath() {
  return useTagApi().path;
}
