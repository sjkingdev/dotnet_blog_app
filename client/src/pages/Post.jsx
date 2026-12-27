import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from '@tanstack/react-router';
import { meQuery, postQuery } from '../queries.js';
import PostMeta from '../components/PostMeta.jsx';

export default function Post() {
  const { postId } = useParams({ strict: false });
  const { data: post, isPending, error } = useQuery(postQuery(postId));
  const { data: user } = useQuery(meQuery);

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;

  return (
    <article className="post">
      <h1 className="post__title">{post.title}</h1>
      <PostMeta post={post} />
      {!post.isPublished && <span className="badge badge--hidden">Hidden</span>}
      {post.imageUrl && <img className="post__image" src={post.imageUrl} alt="" />}
      <div className="post__body">{post.body}</div>
      {user?.id === post.authorId && (
        <Link to="/edit/$postId" params={{ postId: String(post.id) }} className="button">Edit</Link>
      )}
    </article>
  );
}
