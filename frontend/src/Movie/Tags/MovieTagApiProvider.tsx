import React, { ReactNode } from 'react';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { TagApiProvider } from 'Tags/TagApiContext';

interface MovieTagApiProviderProps {
  children: ReactNode;
}

function MovieTagApiProvider({ children }: MovieTagApiProviderProps) {
  return (
    <TagApiProvider path="/movie/tag" apiRoot={MOVIE_API_ROOT}>
      {children}
    </TagApiProvider>
  );
}

export default MovieTagApiProvider;
