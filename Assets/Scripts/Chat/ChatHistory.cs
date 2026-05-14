using System;
using System.Collections.Generic;

namespace Chat
{
    public class ChatHistory
    {
        private const int MaxEntries = 50;
        private readonly List<string> _entries = new();
        private int _index;

        public ChatHistory()
        {
            _index = _entries.Count;
        }

        public void Add(string input)
        {
            if (_entries.Count >= MaxEntries)
                _entries.RemoveAt(0);

            _entries.Add(input);
            ResetNavigation();
        }

        public string NavigateUp()
        {
            return Navigate(-1);
        }

        public string NavigateDown()
        {
            return Navigate(+1);
        }

        public void ResetNavigation()
        {
            _index = _entries.Count;
        }

        private string Navigate(int direction)
        {
            if (_entries.Count == 0) return "";

            _index = Math.Clamp(_index + direction, 0, _entries.Count);

            return _index != _entries.Count ? _entries[_index] : "";
        }
    }
}