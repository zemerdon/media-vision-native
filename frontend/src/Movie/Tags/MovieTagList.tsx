import React from 'react';
import TagList from 'Components/TagList';
import { useTagList } from 'Tags/useTags';
import MovieTagApiProvider from './MovieTagApiProvider';

interface Props {
  tags: number[];
}

function MovieTagListContent({ tags }: Props) {
  const tagList = useTagList();
  return <TagList tags={tags} tagList={tagList} />;
}

function MovieTagList(props: Props) {
  return (
    <MovieTagApiProvider>
      <MovieTagListContent {...props} />
    </MovieTagApiProvider>
  );
}

export default MovieTagList;
