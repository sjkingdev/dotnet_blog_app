import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { myPostsQuery, useDeletePost, useToggleVisibility } from '../queries.js';
import PostMeta from '../components/PostMeta.jsx';

export default function Dashboard() {
  const { data: posts, isPending, error } = useQuery(myPostsQuery);
  const toggle = useToggleVisibility();
  const remove = useDeletePost();

  if (isPending) return <p className="status">Loading…</p>;
  if (error) return <p className="status status--error">{error.message}</p>;

  const actionError = toggle.error || remove.error;

  return (
    <section>
      <h1 className="page__title">My posts</h1>
      {actionError && <p className="status status--error" role="alert">{actionError.message}</p>}
      {!posts.length && (
        <p className="status">
          Nothing here yet. <Link to="/new">Write your first post</Link>
        </p>
      )}
      {posts.map((post) => {
        const params = { postId: String(post.id) };
        return (
          <article key={post.id} className={`card ${post.isPublished ? '' : 'card--hidden'}`}>
            {post.imageUrl && <img className="card__image" src={post.imageUrl} alt="" />}
            <h2 className="card__title">
              <Link to="/posts/$postId" params={params}>{post.title}</Link>
            </h2>
            <PostMeta post={post} />
            <p className="card__meta">
              <span className={`badge ${post.isPublished ? 'badge--live' : 'badge--hidden'}`}>
                {post.isPublished ? 'Visible' : 'Hidden'}
              </span>
            </p>
            <div className="card__actions">
              <Link to="/edit/$postId" params={params} className="button button--ghost">Edit</Link>
              <button
                className="button button--ghost"
                disabled={toggle.isPending}
                onClick={() => toggle.mutate({ id: post.id, isPublished: !post.isPublished })}
              >
                {post.isPublished ? 'Hide' : 'Show'}
              </button>
              <button
                className="button button--danger"
                disabled={remove.isPending}
                onClick={() => window.confirm(`Delete "${post.title}"?`) && remove.mutate(post.id)}
              >
                Delete
              </button>
            </div>
          </article>
        );
      })}
    </section>
  );
}
