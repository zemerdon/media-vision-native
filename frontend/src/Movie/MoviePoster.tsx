import React, { useCallback, useMemo, useState } from 'react';
import Movie, { MovieImage } from './Movie';

interface MoviePosterProps {
  movie: Movie;
  className?: string;
  style?: React.CSSProperties;
  size?: number;
  onError?: () => void;
  onLoad?: () => void;
}

function getImageUrl(images: MovieImage[], size: number) {
  const image = images.find((item) => item.coverType === 'poster');

  if (!image) {
    return null;
  }

  const url = image.url || image.remoteUrl;

  if (!url) {
    return null;
  }

  return image.url ? url.replace('poster.jpg', `poster-${size}.jpg`) : url;
}

function MoviePoster({
  movie,
  className,
  style,
  size = 500,
  onError,
  onLoad,
}: MoviePosterProps) {
  const [hasError, setHasError] = useState(false);
  const placeholder = `${window.MediaVision.urlBase}/Content/Images/poster-dark.png`;
  const imageUrl = useMemo(
    () => getImageUrl(movie.images ?? [], size),
    [movie.images, size]
  );
  const src = !hasError && imageUrl ? imageUrl : placeholder;

  const handleError = useCallback(() => {
    setHasError(true);
    onError?.();
  }, [onError]);

  const handleLoad = useCallback(() => {
    if (imageUrl && !hasError) {
      onLoad?.();
    }
  }, [hasError, imageUrl, onLoad]);

  return (
    <img
      className={className}
      style={style}
      src={src}
      loading="lazy"
      decoding="async"
      alt={`${movie.title} poster`}
      onError={handleError}
      onLoad={handleLoad}
    />
  );
}

export default MoviePoster;
