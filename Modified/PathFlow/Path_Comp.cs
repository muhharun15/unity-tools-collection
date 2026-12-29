//    MIT License
//    
//    Copyright (c) 2017 Dustin Whirle
//    
//    My Youtube stuff: https://www.youtube.com/playlist?list=PL-sp8pM7xzbVls1NovXqwgfBQiwhTA_Ya
//    
//    Permission is hereby granted, free of charge, to any person obtaining a copy
//    of this software and associated documentation files (the "Software"), to deal
//    in the Software without restriction, including without limitation the rights
//    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
//    copies of the Software, and to permit persons to whom the Software is
//    furnished to do so, subject to the following conditions:
//    
//    The above copyright notice and this permission notice shall be included in all
//    copies or substantial portions of the Software.
//    
//    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
//    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
//    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
//    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
//    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
//    OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
//    SOFTWARE.

// ================================================================
// OPTIMIZATION NOTES (why the editor was lagging with many paths)
// ================================================================
// 1) OnDrawGizmos() runs EVERY FRAME for EVERY object with gizmos on,
//    even if it's not selected. The original code called Update_Path()
//    unconditionally inside DrawGizmos(), which:
//      - allocated 3 new arrays every single call (GC churn)
//      - renamed every child GameObject every single call, which is
//        expensive in-editor (hierarchy repaint / naming overhead)
//      - rebuilt the whole spline even if nothing had moved
//    With many Path_Comp objects in the scene this compounds badly.
//
// 2) Path.GetPathPoint() searched for the segment index with a linear
//    while-loop. Called once per particle per frame, this is O(n) per
//    particle. Switched to binary search (O(log n)) since _distances
//    is already sorted ascending.
//
// Fix: cache child positions/up vectors and only rebuild the path when
// something has actually changed (a cheap, allocation-free comparison
// loop), reuse arrays instead of reallocating, and only rename a child
// GameObject if its name is actually wrong.
// ================================================================

using UnityEngine;
using System.Collections;

namespace BLINDED_AM_ME{


	[ExecuteInEditMode]
	public class Path_Comp : MonoBehaviour {

		// inspector variables
		public bool 	isSmooth  = true;
		public bool     isCircuit = false;

		[Range(0.01f, 1.0f)]
		public float    gizmoLineSize = 1.0f;  

		[HideInInspector]
		public Path _path = new Path();

		public float TotalDistance {
			get{
				return _path.TotalDistance;
			}
		}

		// ---- caching for dirty-check (avoids per-frame allocs/renames) ----
		private Vector3[] _points;
		private Vector3[] _ups;
		private Vector3[] _cachedLocalPositions;
		private Vector3[] _cachedUpDirs;
		private int        _cachedChildCount = -1;
		private bool        _cachedIsCircuit;

		// tracks whether _path currently holds a real, built spline
		// (as opposed to having just been reset to `new Path()`).
		// This is what actually fixes the NullReferenceException:
		// childCount matching the cache is not enough on its own to
		// prove SetPoints() has ever run for the current state.
		private bool _hasValidPath = false;

	#if UNITY_EDITOR
		void Reset(){
			ForceRebuildNextUpdate();
			Update_Path(true);
		}
	#endif

		void Awake(){
			ForceRebuildNextUpdate();
			Update_Path(true);
		}

		// Domain reloads (script recompiles), entering/exiting Play mode,
		// and Undo/Redo can all recreate this component's managed instance
		// without necessarily re-running Awake() in every Unity version.
		// OnEnable fires reliably in all of those cases, so force a clean
		// rebuild there too - this is what was missing before.
		void OnEnable(){
			ForceRebuildNextUpdate();
			Update_Path(true);
		}

		private void ForceRebuildNextUpdate(){
			_cachedChildCount = -1;
			_hasValidPath = false;
		}

		/// <summary>
		/// Rebuilds the path only if something actually changed
		/// (child count, a child's local position, or a child's up vector),
		/// or if we don't yet have a validly built path.
		/// Pass force=true to always rebuild (e.g. on Awake/Reset/OnEnable).
		/// </summary>
		public void Update_Path(bool force = false){

			int childCount = transform.childCount;

			bool needsRebuild = force
				|| childCount != _cachedChildCount
				|| isCircuit != _cachedIsCircuit
				|| (childCount > 1 && !_hasValidPath);

			if(!needsRebuild){
				for(int i=0; i<childCount; i++){
					Transform child = transform.GetChild(i);
					if(child.localPosition != _cachedLocalPositions[i] ||
					   child.up != _cachedUpDirs[i]){
						needsRebuild = true;
						break;
					}
				}
			}

			if(!needsRebuild)
				return;

			// (re)allocate only when the child count actually changes
			if(_points == null || _points.Length != childCount){
				_points = new Vector3[childCount];
				_ups = new Vector3[childCount];
				_cachedLocalPositions = new Vector3[childCount];
				_cachedUpDirs = new Vector3[childCount];
			}

			for(int i=0; i<childCount; i++){
				Transform child = transform.GetChild(i);

	#if UNITY_EDITOR
				// only touch the name if it's actually wrong -
				// avoids expensive per-frame renaming
				string expectedName = "point " + i;
				if(child.name != expectedName)
					child.gameObject.name = expectedName;
	#endif

				Vector3 localPos = child.localPosition;
				Vector3 up = child.up;

				_points[i] = localPos;
				_ups[i] = transform.InverseTransformDirection(up);

				_cachedLocalPositions[i] = localPos;
				_cachedUpDirs[i] = up;
			}

			_cachedChildCount = childCount;
			_cachedIsCircuit = isCircuit;

			if(childCount > 1){
				_path.SetPoints(_points, _ups, isCircuit);
				_hasValidPath = true;
			}else{
				_hasValidPath = false;
			}
		}

		public Path_Point GetPathPoint(float dist){
			return _path.GetPathPoint(dist, isSmooth);
		}

		/// <summary>True once the path has at least 2 points and has been built.</summary>
		public bool HasValidPath{
			get{ return _hasValidPath; }
		}

		#region Gizmo

		private void OnDrawGizmos()
		{
			DrawGizmos(false);
		}


		private void OnDrawGizmosSelected()
		{
			DrawGizmos(true);
		}


		private void DrawGizmos(bool selected)
		{

			Update_Path();

			if(transform.childCount > 1 && _hasValidPath){
				
			}else{
				return;
			}

			Path_Point prev = GetPathPoint(0.0f);
			float dist = -gizmoLineSize;
			do{

				dist = Mathf.Clamp(dist + gizmoLineSize, 0, _path.TotalDistance);

				Path_Point next = GetPathPoint(dist);

				Gizmos.color = selected ? new Color(0, 1, 1, 1) : new Color(0, 1, 1, 0.5f);
				Gizmos.DrawLine(transform.TransformPoint(prev.point), transform.TransformPoint(next.point));
				Gizmos.color = selected ? Color.green : new Color(0, 1, 0, 0.5f);
				Gizmos.DrawLine(transform.TransformPoint(next.point), transform.TransformPoint(next.point) + transform.TransformDirection(next.up * gizmoLineSize));
				Gizmos.color = selected ? Color.red : new Color(1, 0, 0, 0.5f);
				Gizmos.DrawLine(transform.TransformPoint(next.point), transform.TransformPoint(next.point) + transform.TransformDirection(next.right * gizmoLineSize));

				prev = next;

			}while(dist < _path.TotalDistance);

		}

		#endregion

	}

	public struct Path_Point
	{
		public Vector3 point;
		public Vector3 forward;
		public Vector3 up;
		public Vector3 right;


		public Path_Point(Vector3 point, Vector3 forward, Vector3 up, Vector3 right)
		{
			this.point = point;
			this.forward = forward;
			this.up = up;
			this.right = right;
		}
	}

	public class Path{
		
		public float TotalDistance;

		private Vector3[]   _points;
		private Vector3[]   _upDirections;
		private float[]     _distances;

		private bool        _isCircuit = false;
		private int         _numPoints;


		// repeatedly used values
		private Path_Point  _pathPoint = new Path_Point();
		private float       _interpolation = 0.0f;
		private int[]       _four_indices = new int[]{ 0,1,2,3 }; 
		private Vector3[]   _four_points  = new Vector3[]{ Vector3.zero,Vector3.zero,Vector3.zero,Vector3.zero };


		public void SetPoints(Vector3[] points, Vector3[] ups, bool isCircuit){

			_isCircuit = isCircuit;
			_numPoints = points.Length;
		
			_points = points;
			_upDirections = ups;

			TotalDistance = 0.0f;
			_distances = new float[ _isCircuit ? _numPoints+1 : _numPoints];
			for (int i=0; i<_numPoints-1; ++i){
				_distances[i] = TotalDistance;
				TotalDistance += Vector3.Distance(
					_points[i],
					_points[i+1]);
			}

			// oneMore
			if(_isCircuit){
				_distances[_numPoints-1] = TotalDistance;
				TotalDistance += Vector3.Distance(
					_points[_numPoints-1],
					_points[0]);
			}

			_upDirections[_numPoints-1] = ups[_numPoints-1];
			_distances[_distances.Length-1] = TotalDistance;

		}

		/// <summary>
		/// Binary search for the first segment index whose distance is
		/// >= dist. _distances is sorted ascending, so this replaces the
		/// old O(n) linear scan with O(log n) - matters a lot when this
		/// runs once per particle per frame.
		/// </summary>
		private int FindSegmentIndex(float dist){

			// defensive: should not happen (Path_Comp guards against this),
			// but never let this throw - just report "no segment" safely.
			if(_distances == null || _distances.Length < 2)
				return -1;

			int lo = 1;
			int hi = _distances.Length - 1;

			while(lo < hi){
				int mid = (lo + hi) >> 1;
				if(_distances[mid] < dist)
					lo = mid + 1;
				else
					hi = mid;
			}

			return lo;
		}

		public Path_Point GetPathPoint(float dist, bool isSmooth){

			// defensive: path hasn't been built yet (e.g. called before
			// SetPoints has run) - return a harmless default instead of
			// throwing, callers should be checking childCount/HasPoints
			// anyway, but this makes it impossible to crash from here.
			if(_points == null || _numPoints < 2 || _distances == null){
				_pathPoint.point = Vector3.zero;
				_pathPoint.forward = Vector3.forward;
				_pathPoint.up = Vector3.up;
				_pathPoint.right = Vector3.right;
				return _pathPoint;
			}

			if(_isCircuit)
				dist = (dist+TotalDistance) % TotalDistance;
			else
				dist = Mathf.Clamp(dist, 0.0f, TotalDistance);

			// find segment index (binary search instead of linear scan)
			int index = FindSegmentIndex(dist);

			if(index < 0){
				_pathPoint.point = _points[0];
				_pathPoint.forward = Vector3.forward;
				_pathPoint.up = Vector3.up;
				_pathPoint.right = Vector3.right;
				return _pathPoint;
			}

			// the segment in the middle
			_interpolation = Mathf.InverseLerp(
				_distances[index-1],
				_distances[index],
				dist);

			index = index % _numPoints;

			if(_isCircuit){

				_four_indices[0] = ((index - 2) + _numPoints)%_numPoints;
				_four_indices[1] = ((index - 1) + _numPoints)%_numPoints;
				_four_indices[2] = index % _numPoints;
				_four_indices[3] = (index + 1) % _numPoints;


			}else{

				_four_indices[0] = Mathf.Clamp(index - 2, 0, _numPoints-1);
				_four_indices[1] = ((index - 1) + _numPoints)%_numPoints;
				_four_indices[2] = index % _numPoints;
				_four_indices[3] = Mathf.Clamp(index + 1, 0, _numPoints-1);
			}

			if (isSmooth)
			{

				// assign the four points with the segment in the middle
				_four_points[0] = _points[_four_indices[0]];
				_four_points[1] = _points[_four_indices[1]];
				_four_points[2] = _points[_four_indices[2]];
				_four_points[3] = _points[_four_indices[3]];

				// you need two points to get a forward direction
				_pathPoint.point = Math_Functions.CatmullRom(
					_four_points[0],
					_four_points[1],
					_four_points[2],
					_four_points[3],
					_interpolation);
				_pathPoint.forward = Math_Functions.CatmullRom(
					_four_points[0],
					_four_points[1],
					_four_points[2],
					_four_points[3],
					_interpolation+0.01f) - _pathPoint.point;

				_pathPoint.forward.Normalize();
			}
			else // strait shooting
			{
				_pathPoint.point = Vector3.Lerp(
					_points[_four_indices[1]], 
					_points[_four_indices[2]],
					_interpolation);

				_pathPoint.forward = _points[_four_indices[2]] - _points[_four_indices[1]];
				_pathPoint.forward.Normalize();
			}

			// 90 degree turn to right
			_pathPoint.right = Vector3.Cross(
				Vector3.Lerp(
					_upDirections[_four_indices[1]],
					_upDirections[_four_indices[2]],
					_interpolation), // lerp
				_pathPoint.forward).normalized; // cross

			// 90 degree turn to up
			_pathPoint.up = Vector3.Cross(_pathPoint.forward, _pathPoint.right).normalized; 

			// now all directions are 90 degrees from each other

			return _pathPoint;
		}
			
	}
}
